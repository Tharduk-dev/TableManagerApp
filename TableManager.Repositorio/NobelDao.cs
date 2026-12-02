using TableManager.Modelo;
using TableManager.Repositorio.Data;
using TableManager.Repositorio.Interfaces;

using Microsoft.EntityFrameworkCore;

namespace TableManager.Repositorio;

public class NobelDao (ApplicationDbContext context) : INobelDao
{
    public async Task<List<NobelDto>> GetAllAsync()
    {
        return await context.NobelData.AsNoTracking().ToListAsync();
    }

    public async Task<NobelDto?> GetByIdAsync(int id)
    {
        return await context.NobelData.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
    }

    public async Task InsertAsync(NobelDto nobel)
    {
        context.NobelData.Add(nobel);
        await context.SaveChangesAsync();
    }

    public async Task UpdateAsync(NobelDto nobel)
    {
        context.NobelData.Update(nobel);
        await context.SaveChangesAsync();
    }

    public async Task DeleteAsync(NobelDto nobel)
    {
        context.NobelData.Remove(nobel);
        await context.SaveChangesAsync();
    }
}