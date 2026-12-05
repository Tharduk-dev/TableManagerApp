using TableManager.Modelo;
using TableManager.Repositorio.Data;
using TableManager.Repositorio.Interfaces;

using Microsoft.EntityFrameworkCore;
using TableManager.Contracts.DTOs;
using TableManager.Contracts.Enums;
using TableManager.Repositorio.Extensions;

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

    public async Task<int> ImportAsync(List<NobelDto> nobels, ImportMode mode)
    {
        using var transaction = await context.Database.BeginTransactionAsync();
        if (mode == ImportMode.Replace)
        {
            await context.NobelData.ExecuteDeleteAsync();
        }
        else
        {
            var existing = await GetAllAsync();
            var keys = existing.Select(n => n.GetImportKey()).ToHashSet();
            nobels = nobels.Where(n => keys.Add(n.GetImportKey())).ToList();
        }
        
        context.NobelData.AddRange(nobels);

        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        
        return nobels.Count;
    }

    public async Task<PagedResult<NobelDto>> QueryAsync(NobelQuery query)
    {
        var source = context.NobelData.AsNoTracking().ApplyFilters(query);
        var totalCount = await source.CountAsync();
        var items = new List<NobelDto>();

        if ((long)(query.Page - 1) * query.PageSize < totalCount)
        {
            items = await source.OrderBy(n => n.Id)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize).ToListAsync();
        }
        
        return new PagedResult<NobelDto>(items, query.Page, query.PageSize, totalCount);
    }
}