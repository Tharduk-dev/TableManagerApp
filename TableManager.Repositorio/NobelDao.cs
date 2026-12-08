using TableManager.Modelo;
using TableManager.Repositorio.Data;
using TableManager.Repositorio.Interfaces;

using Microsoft.EntityFrameworkCore;
using TableManager.Contracts.DTOs;
using TableManager.Contracts.Enums;
using TableManager.Repositorio.Extensions;

namespace TableManager.Repositorio;

/// <summary>
/// Implementación conectada de INobelDao mediante Entity Framework
/// Las modificaciones se guardan directamente en la base de datos
/// </summary>
/// <param name="context">Contexto de Entity Framework del ámbito de la petición</param>
public class NobelDao (ApplicationDbContext context) : INobelDao
{
    // Consultar todos los registros sin activar el seguimiento de cambios de Entity Framework
    public async Task<List<NobelDto>> GetAllAsync()
    {
        return await context.NobelData.AsNoTracking().ToListAsync();
    }

    // Consultar por ID interno sin seguimiento de cambios
    public async Task<NobelDto?> GetByIdAsync(int id)
    {
        return await context.NobelData.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
    }

    // Añadir el registro y guardar los cambios la base de datos genera su ID
    // Gestiona la lógica para LaureateId 
    public async Task<bool> InsertAsync(NobelDto nobel)
    {
        using var transaction = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        if (nobel.LaureateId == 0)
        {
            var maxId = await context.NobelData.Select(n => (int?)n.LaureateId).MaxAsync() ?? 0;
            nobel.LaureateId = maxId + 1;
        }
        else
        {
            var existing = await context.NobelData
                .AsNoTracking()
                .Where(n => n.LaureateId == nobel.LaureateId)
                .OrderByDescending(n => n.Year)
                .ThenBy(n => n.Id)
                .FirstOrDefaultAsync();

            if (existing is null) return false;
            
            nobel.CopyLaureateFrom(existing);
        }
            
        
        context.NobelData.Add(nobel);
        await context.SaveChangesAsync();
        await transaction.CommitAsync();

        return true;
    }

    // Marcar el objeto recibido como modificado y guardar los cambios
    public async Task UpdateAsync(NobelDto nobel)
    {
        context.NobelData.Update(nobel);
        await context.SaveChangesAsync();
    }

    // Marcar el registro para eliminarlo y guardar la operación
    public async Task DeleteAsync(NobelDto nobel)
    {
        context.NobelData.Remove(nobel);
        await context.SaveChangesAsync();
    }

    // Importar los registros en una transacción para que las modificaciones se confirmen conjuntamente
    public async Task<int> ImportAsync(List<NobelDto> nobels, ImportMode mode)
    {
        // Iniciar la transacción antes de eliminar o insertar registros
        using var transaction = await context.Database.BeginTransactionAsync();
        
        // En una importación sustitutiva, eliminar todos los registros existentes
        if (mode == ImportMode.Replace)
        {
            await context.NobelData.ExecuteDeleteAsync();
        }
        else
        {
            // En modo incremental, obtener las claves existentes para filtrar los duplicados
            var existing = await GetAllAsync();
            
            // HashSet.Add también evita claves repetidas dentro de la lista recibida
            var keys = existing.Select(n => n.GetImportKey()).ToHashSet();
            nobels = nobels.Where(n => keys.Add(n.GetImportKey())).ToList();
        }
        
        // Insertar el conjunto de registros que ha superado el filtrado
        context.NobelData.AddRange(nobels);

        await context.SaveChangesAsync();
        // Confirmar la transacción solo después de guardar los cambios
        await transaction.CommitAsync();
        
        return nobels.Count;
    }

    // Ejecutar una consulta paginada sobre la base de datos
    public async Task<PagedResult<NobelDto>> QueryAsync(NobelQuery query)
    {
        // Aplicar los filtros comunes a la consulta sin materializar todavía los registros
        var source = context.NobelData.AsNoTracking().ApplyFilters(query);
        
        // Obtener el total filtrado para calcular la paginación
        var totalCount = await source.CountAsync();
        var items = new List<NobelDto>();

        // Evitar consultar una página cuyo desplazamiento queda fuera de los resultados
        if ((long)(query.Page - 1) * query.PageSize < totalCount)
        {
            // Ordenar por ID para que la paginación sea estable y recuperar solo la página solicitada
            items = await source.OrderBy(n => n.Id)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize).ToListAsync();
        }
        
        return new PagedResult<NobelDto>(items, query.Page, query.PageSize, totalCount);
    }
}