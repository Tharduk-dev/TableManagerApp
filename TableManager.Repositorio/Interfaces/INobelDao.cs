using TableManager.Modelo;
using TableManager.Contracts.DTOs;
using TableManager.Contracts.Enums;

namespace TableManager.Repositorio.Interfaces;

public interface INobelDao
{
    Task<List<NobelDto>> GetAllAsync();
    Task<NobelDto?> GetByIdAsync(int id);
    Task InsertAsync(NobelDto nobel);
    Task UpdateAsync(NobelDto nobel);
    Task DeleteAsync(NobelDto nobel);

    Task<int> ImportAsync(List<NobelDto> nobels, ImportMode mode);
    
    Task<PagedResult<NobelDto>> QueryAsync(NobelQuery query);
}