using System.Data;
using MySql.Data.MySqlClient;
using TableManager.Modelo;
using TableManager.Repositorio.Interfaces;
using TableManager.Repositorio.Mappers;

namespace TableManager.Repositorio;

public class NobelDisconnectedDao(string connectionString) : INobelDao
{
    public Task<List<NobelDto>> GetAllAsync()
    {
        var table = LoadData();
        return Task.FromResult(DataRowMapper<NobelDto>.ToDtoList(table));
    }

    public Task<NobelDto?> GetByIdAsync(int id)
    {
        var table = LoadData();
        var row = table.Rows.Find(id);
        
        return Task.FromResult(row is null ? null : DataRowMapper<NobelDto>.ToDto(row));
    }

    public Task UpdateAsync(NobelDto nobel)
    {
        var table = LoadData();
        var row = table.Rows.Find(nobel.Id);
        
        if (row is null) throw new KeyNotFoundException($"Nobel with id {nobel.Id} no encontrado");
        
        DataRowMapper<NobelDto>.ToRow(nobel, row);
        SaveChanges(table);
        return Task.CompletedTask;
    }

    public Task DeleteAsync(NobelDto  nobel)
    {
        var table = LoadData();
        var row = table.Rows.Find(nobel.Id);
        
        if (row is null) return Task.CompletedTask;

        row.Delete();
        SaveChanges(table);
        return Task.CompletedTask;
    }

    public Task InsertAsync(NobelDto nobel)
    {
        var table = LoadData();
        var row = table.NewRow();
        
        DataRowMapper<NobelDto>.ToRow(nobel, row, nameof(NobelDto.Id));
        
        table.Rows.Add(row);
        SaveChanges(table);
        return Task.CompletedTask;
    }
    
    
    
    
    
    
    private static NobelDto MapRow(DataRow row)
    {
        return DataRowMapper<NobelDto>.ToDto(row);
    }
    
    private DataTable LoadData()
    {
        var query = "SELECT * FROM nobel";
        
        using var connection = new MySqlConnection(connectionString);
        using var adapter = new MySqlDataAdapter(query, connection);

        adapter.MissingSchemaAction = MissingSchemaAction.AddWithKey;

        var dataSet = new DataSet();
        adapter.Fill(dataSet, "nobel");
        return dataSet.Tables["nobel"]!;
    }

    private void SaveChanges(DataTable table)
    {
        var query = "SELECT * FROM nobel";
        
        using var connection = new MySqlConnection(connectionString);
        using var adapter = new MySqlDataAdapter(query, connection);
        using var builder = new MySqlCommandBuilder(adapter);
        
        adapter.Update(table);
    }
}