using TableManager.Contracts.DTOs;
using TableManager.Modelo;

namespace TableManager.Repositorio.Extensions;

public static class NobelQueryExtensions
{
    public static IQueryable<NobelDto> ApplyFilters(this IQueryable<NobelDto> source, NobelQuery query)
    {
        if (query.Year.HasValue)
            source = source.Where(n => n.Year == query.Year.Value);

        if (!string.IsNullOrWhiteSpace(query.Name))
        {
            var name = query.Name.Trim().ToLowerInvariant();
            source = source.Where(n => n.FullName.ToLower().Contains(name));
        }

        if (!string.IsNullOrWhiteSpace(query.Country))
        {
            var country = query.Country.Trim().ToLowerInvariant();
            source = source.Where(n => n.BirthCountry != null && n.BirthCountry.ToLower().Contains(country));
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var category = query.Category.Trim().ToLowerInvariant();
            source = source.Where(n => n.Category.ToLower() == category);
        }

        if (!string.IsNullOrWhiteSpace(query.Sex))
        {
            var sex = query.Sex.Trim().ToLowerInvariant();
            source = source.Where(n => n.Sex != null && n.Sex.ToLower().Equals(sex));
        }

        return source;
    }
}