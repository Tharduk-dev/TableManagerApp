using TableManager.Modelo;

namespace TableManager.Repositorio.Interfaces;

public interface INobelDao
{
    Task<List<NobelDto>> GetAllAsync();
    Task<NobelDto?> GetByIdAsync(int id);
    Task InsertAsync(NobelDto nobel);
    Task UpdateAsync(NobelDto nobel);
    Task DeleteAsync(NobelDto nobel);
}