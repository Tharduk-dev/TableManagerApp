using System.Data;
using MySql.Data.MySqlClient;
using TableManager.Modelo;
using TableManager.Repositorio.Interfaces;
using TableManager.Repositorio.Mappers;

namespace TableManager.Repositorio;

public class NobelDisconnectedDao(string connectionString) : INobelDao
{
    private DataSet? _dataSet;
    private readonly Lock _lock = new();
    private int _nextTemporaryId = -1;
    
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
                row is null || row.RowState != DataRowState.Deleted 
                    ? null
                    : DataRowMapper<NobelDto>.ToDto(row)
            );
        }
    }
    
    public Task InsertAsync(NobelDto nobel)
    {
        lock (_lock)
        {
            nobel.Id = _nextTemporaryId--;
            var row = Table.NewRow();
            DataRowMapper<NobelDto>.ToRow(nobel, row);
            Table.Rows.Add(row);
            return Task.CompletedTask;
        }
    }

    public Task UpdateAsync(NobelDto nobel)
    {
        lock (_lock)
        {
            var row = Table.Rows.Find(nobel.Id);
            if (row is null) throw new KeyNotFoundException("Nobel no encontrado");
            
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

    public void UnloadData()
    {
        lock (_lock)
        {
            if (_dataSet?.HasChanges() == true)
                throw new InvalidOperationException("Existen cambios pendientes de guardar");
            
            _dataSet?.Dispose();
            _dataSet = null;
            _nextTemporaryId = -1;
            
        }
    }
    
    public void SaveChanges(DataTable table)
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
    
    private static NobelDto MapRow(DataRow row)
    {
        return DataRowMapper<NobelDto>.ToDto(row);
    }
    
    private void LoadData()
    {
        lock (_lock)
        {
            if (_dataSet is not null) return;
            var query = "SELECT * FROM nobel";
            
            using var connection = new MySqlConnection(connectionString);
            using var adapter = new MySqlDataAdapter(query, connection);

            adapter.MissingSchemaAction = MissingSchemaAction.AddWithKey;

            var dataSet = new DataSet();
            adapter.Fill(dataSet, "nobel");
            
            var idColumn = dataSet.Tables["nobel"].Columns[nameof(NobelDto.Id)]!;
            idColumn.AutoIncrement = true;
            idColumn.AutoIncrementSeed = -1;
            idColumn.AutoIncrementStep = -1;
            
            
            _dataSet = dataSet;
        }
    }
}