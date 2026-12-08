using TableManager.Modelo;
using TableManager.Contracts.DTOs;
using TableManager.Contracts.Enums;

namespace TableManager.Repositorio.Interfaces;

/// <summary>
/// Contrato común de los DAO de premios Nobel.
/// Permite utilizar Entity Framework o DataSet sin cambiar la lógica de los consumidores, aplicando el principio Open/Closed
/// </summary>
public interface INobelDao
{
    // Operaciones CRUD compartidas por ambos mecanismos de persistencia
    Task<List<NobelDto>> GetAllAsync();
    Task<NobelDto?> GetByIdAsync(int id);
    Task<bool> InsertAsync(NobelDto nobel);
    Task UpdateAsync(NobelDto nobel);
    Task DeleteAsync(NobelDto nobel);

    // Importar una lista según el modo solicitado y devolver el número de registros incorporados
    Task<int> ImportAsync(List<NobelDto> nobels, ImportMode mode);
    
    // Aplicar los filtros y devolver únicamente la página solicitada junto con el total
    Task<PagedResult<NobelDto>> QueryAsync(NobelQuery query);
}