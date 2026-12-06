using System.Data;
using MySql.Data.MySqlClient;
using TableManager.Contracts.DTOs;
using TableManager.Contracts.Enums;
using TableManager.Modelo;
using TableManager.Repositorio.Extensions;
using TableManager.Repositorio.Interfaces;
using TableManager.Repositorio.Mappers;
using TableManager.Repositorio.Models;

namespace TableManager.Repositorio;

public class NobelDisconnectedDao(string connectionString) : INobelDao
{
    private int _nextId;
    private DataSet? _dataSet;
    
    // Usamos stack por ser una pila donde el primero es el último generado
    private readonly Stack<NobelOperation> _history = new(); 
    
    private readonly Lock _lock = new();
    
    private DataTable Table => _dataSet?.Tables["nobel"]
        ?? throw new InvalidOperationException("El DataSet no está inicializado");
    
    public Task<List<NobelDto>> GetAllAsync()
    {
        lock (_lock)
        {
            var table = Table.AsEnumerable()
                .Where(row => row.RowState != DataRowState.Deleted)
                .Select(DataRowMapper<NobelDto>.ToDto).ToList();
            return Task.FromResult(table);
        }
    }

    public Task<NobelDto?> GetByIdAsync(int id)
    {
        lock (_lock)
        {
            var row = Table.Rows.Find(id);
            return Task.FromResult(
                row is null || row.RowState == DataRowState.Deleted 
                    ? null
                    : DataRowMapper<NobelDto>.ToDto(row)
            );
        }
    }
    
    public Task InsertAsync(NobelDto nobel)
    {
        lock (_lock)
        {
            var row = Table.NewRow();
            DataRowMapper<NobelDto>.ToRow(nobel, row, nameof(NobelDto.Id));
            row[nameof(NobelDto.Id)] = _nextId;
            Table.Rows.Add(row);
            nobel.Id = _nextId;
            _nextId++;
            
            // historial
            var operation = new NobelOperation(OperationType.Insert, null, DataRowMapper<NobelDto>.ToDto(row));
            _history.Push(operation);
            
            return Task.CompletedTask;
        }
    }

    public Task UpdateAsync(NobelDto nobel)
    {
        lock (_lock)
        {
            var row = Table.Rows.Find(nobel.Id);
            if (row is null) throw new KeyNotFoundException("Nobel no encontrado");
            if (row.RowState == DataRowState.Deleted) throw new InvalidOperationException("Nobel no existe");
            
            var before = DataRowMapper<NobelDto>.ToDto(row);
            var beforeState = row.RowState;
            
            DataRowMapper<NobelDto>.ToRow(nobel, row, nameof(NobelDto.Id));
            var after = DataRowMapper<NobelDto>.ToDto(row);
            
            var operation = new NobelOperation(OperationType.Update, before, after, beforeState);
            _history.Push(operation);
            
            return Task.CompletedTask;
        }
    }

    public Task DeleteAsync(NobelDto  nobel)
    {
        lock (_lock)
        {
            var row = Table.Rows.Find(nobel.Id);
            if (row is not null && row.RowState != DataRowState.Deleted)
            {
                var before = DataRowMapper<NobelDto>.ToDto(row);
                var beforeState = row.RowState;
                
                row.Delete();
                
                var operacion = new NobelOperation(OperationType.Delete, before, null, beforeState);
                _history.Push(operacion);
            }
            return Task.CompletedTask;
        }
    }

    public bool HasChanges()
    {
        lock (_lock)
        {
            return _dataSet?.HasChanges() ?? false;
        }
    }
    
    public void LoadData()
    {
        lock (_lock)
        {
            if (_dataSet is not null) return;
            var query = "SELECT * FROM nobel";
            
            using var connection = new MySqlConnection(connectionString);
            using var adapter = new MySqlDataAdapter(query, connection);
            
            connection.Open();

            adapter.MissingSchemaAction = MissingSchemaAction.AddWithKey;

            var dataSet = new DataSet();
            adapter.Fill(dataSet, "nobel");

            query = """
                SELECT AUTO_INCREMENT
                FROM information_schema.TABLES
                WHERE TABLE_SCHEMA = DATABASE()
                AND TABLE_NAME = 'nobel'
            """;
            
            using var sqlQuery = new MySqlCommand(query, connection);
            _nextId = Convert.ToInt32(sqlQuery.ExecuteScalar());
            
            var idColumn = dataSet.Tables["nobel"]!.Columns[nameof(NobelDto.Id)]!;
            idColumn.AutoIncrement = false;
            _dataSet = dataSet;
        }
    }

    public void UnloadData()
    {
        lock (_lock)
        {
            if (_dataSet?.HasChanges() == true)
                throw new InvalidOperationException("Existen cambios pendientes de guardar");
            
            _dataSet?.Dispose();
            _dataSet = null;
            ClearHistory();
        }
    }
    
    public void SaveChanges(bool reload = true)
    {
        lock (_lock)
        {
            if (_dataSet is null) return;
            if (!_dataSet.HasChanges())
            {
                ClearHistory();
                return;
            }
            
            var query = "SELECT * FROM nobel";
            
            using var connection = new MySqlConnection(connectionString);
            using var adapter = new MySqlDataAdapter(query, connection);
            
            using var builder = new MySqlCommandBuilder(adapter);
            
            connection.Open();
            using var transaction = connection.BeginTransaction();
            
            adapter.InsertCommand = builder.GetInsertCommand();
            adapter.UpdateCommand = builder.GetUpdateCommand();
            adapter.DeleteCommand = builder.GetDeleteCommand();
            
            adapter.InsertCommand.Transaction = transaction;
            adapter.UpdateCommand.Transaction = transaction;
            adapter.DeleteCommand.Transaction = transaction;

            adapter.AcceptChangesDuringUpdate = false;

            try
            {
                adapter.Update(Table);
                transaction.Commit();
            }
            catch 
            {
                transaction.Rollback();
                throw;
            }
            
            _dataSet.AcceptChanges();
            ClearHistory();

            if (!reload) return;
            _dataSet.Dispose();
            _dataSet = null;
            LoadData();
        }
    }

    public bool UndoLastChange()
    {
        lock (_lock)
        {
            if (_dataSet is null) return false;
            if (_history.Count == 0) return false;

            var operation = _history.Peek();

            switch (operation.Type)
            {
                case OperationType.Insert:
                {
                    var row = Table.Rows.Find(operation.After!.Id)!;
                    row.Delete();
                    break;
                }
                case OperationType.Update:
                {
                    var row = Table.Rows.Find(operation.Before!.Id)!;
                    if (operation.BeforeState == DataRowState.Unchanged)
                        row.RejectChanges();
                    else
                        DataRowMapper<NobelDto>.ToRow(operation.Before, row, nameof(NobelDto.Id));
                    break;
                }
                case OperationType.Delete:
                {
                    var before = operation.Before!;
                    if (operation.BeforeState == DataRowState.Added)
                    {
                        var row = Table.NewRow();
                        DataRowMapper<NobelDto>.ToRow(before, row);
                        Table.Rows.Add(row);
                    }
                    else
                    {
                        var row = Table.AsEnumerable().Single(r =>
                            r.RowState == DataRowState.Deleted
                            && r.Field<int>("Id", DataRowVersion.Original) == before.Id
                        );

                        row.RejectChanges();

                        if (operation.BeforeState == DataRowState.Modified)
                            DataRowMapper<NobelDto>.ToRow(before, row, nameof(NobelDto.Id));
                    }

                    break;
                }
                case OperationType.Import:
                {
                    _dataSet.Dispose();
                    
                    _dataSet = operation.BeforeImport!;
                    break;
                }
            }

            _history.Pop();
            return true;
        }
    }

    public Task<int> ImportAsync(List<NobelDto> nobels, ImportMode mode)
    {
        lock (_lock)
        {
            var original = _dataSet ?? throw new InvalidOperationException("Sin dataset activo");
            var working = original.Copy();
            var table = working.Tables["nobel"]!;
            var nextId = _nextId;
            
            var rows = table.AsEnumerable()
                .Where(r => r.RowState != DataRowState.Deleted)
                .ToList();
            
            if (mode == ImportMode.Replace)
                foreach (var row in rows)
                    row.Delete();
            else
            {
                var keys = rows.Select(DataRowMapper<NobelDto>.ToDto)
                    .Select(n => n.GetImportKey())
                    .ToHashSet();
                
                nobels = nobels.Where(n => keys.Add(n.GetImportKey())).ToList();
            }

            if (nobels.Count == 0)
            {
                working.Dispose();
                return Task.FromResult(0);
            }

            foreach (var nobel in nobels)
            {
                var row = table.NewRow();
                DataRowMapper<NobelDto>.ToRow(nobel, row, nameof(NobelDto.Id));
                row[nameof(NobelDto.Id)] = nextId++;
                table.Rows.Add(row);
            }

            var operation = new NobelOperation(OperationType.Import, null, null, BeforeImport: original);
            _history.Push(operation);

            _dataSet = working;
            _nextId = nextId;
            
            return Task.FromResult(nobels.Count);
        }
    }

    public async Task<PagedResult<NobelDto>> QueryAsync(NobelQuery query)
    {
        var nobelList = await GetAllAsync();
        var source = nobelList.AsQueryable().ApplyFilters(query);
        var totalCount = source.Count();
        var items = new List<NobelDto>();

        if ((long)(query.Page - 1) * query.PageSize < totalCount)
        {
            items = source.OrderBy(n => n.Id)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize).ToList();
        }
        
        return new PagedResult<NobelDto>(items, query.Page, query.PageSize, totalCount);
    }

    private void ClearHistory()
    {
        while (_history.TryPop(out var operation))
            operation.BeforeImport?.Dispose();
    }
}