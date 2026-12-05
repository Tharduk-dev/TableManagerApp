using System.Data;
using MySql.Data.MySqlClient;
using TableManager.Modelo;
using TableManager.Repositorio.Interfaces;
using TableManager.Repositorio.Mappers;

namespace TableManager.Repositorio;

public class NobelDisconnectedDao(string connectionString) : INobelDao
{
    private DataSet? _dataSet;
    private int _nextId;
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
            
            DataRowMapper<NobelDto>.ToRow(nobel, row, nameof(NobelDto.Id));
            return Task.CompletedTask;
        }
    }

    public Task DeleteAsync(NobelDto  nobel)
    {
        lock (_lock)
        {
            var row = Table.Rows.Find(nobel.Id);
            if (row is not null && row.RowState != DataRowState.Deleted) row.Delete();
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
            
        }
    }
    
    public void SaveChanges()
    {
        lock (_lock)
        {
            if (_dataSet is null) return;
            if (!_dataSet.HasChanges()) return;
            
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
            _dataSet = null;
            LoadData();
        }
    }
}