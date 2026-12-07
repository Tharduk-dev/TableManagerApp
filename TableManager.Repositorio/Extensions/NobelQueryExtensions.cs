using TableManager.Contracts.DTOs;
using TableManager.Modelo;

namespace TableManager.Repositorio.Extensions;

/// <summary>
/// Centraliza la lógica LINQ de filtrado para reutilizarla en los DAO conectado y desconectado
/// </summary>
public static class NobelQueryExtensions
{
    // Aplicar únicamente los filtros informados; la ejecución se mantiene diferida hasta consumir la consulta
    public static IQueryable<NobelDto> ApplyFilters(this IQueryable<NobelDto> source, NobelQuery query)
    {
        // El año se compara por igualdad
        if (query.Year.HasValue)
            source = source.Where(n => n.Year == query.Year.Value);

        // Buscar coincidencias parciales por nombre, sin distinguir mayúsculas y minúsculas
        if (!string.IsNullOrWhiteSpace(query.Name))
        {
            var name = query.Name.Trim().ToLowerInvariant();
            source = source.Where(n => n.FullName.ToLower().Contains(name));
        }

        // Buscar coincidencias parciales en el país de nacimiento cuando existe el dato
        if (!string.IsNullOrWhiteSpace(query.Country))
        {
            var country = query.Country.Trim().ToLowerInvariant();
            source = source.Where(n => n.BirthCountry != null && n.BirthCountry.ToLower().Contains(country));
        }

        // La categoría se compara por igualdad tras normalizar el texto
        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var category = query.Category.Trim().ToLowerInvariant();
            source = source.Where(n => n.Category.ToLower() == category);
        }

        // Comparar el sexo por igualdad, excluyendo valores nulos
        if (!string.IsNullOrWhiteSpace(query.Sex))
        {
            var sex = query.Sex.Trim().ToLowerInvariant();
            source = source.Where(n => n.Sex != null && n.Sex.ToLower().Equals(sex));
        }

        return source;
    }
}