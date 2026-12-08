using System.ComponentModel;
using ModelContextProtocol;
using TableManager.Contracts.DTOs;
using TableManager.Modelo;
using TableManager.ApiClient.Services;
using ModelContextProtocol.Server;

namespace TableManager.MCPServer;

[McpServerToolType]
public static class NobelTools
{
    [McpServerTool(Name = "search_nobel_laureates", Title = "Buscar laureados Nobel", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Busca premios Nobel aplicando filtros opcionales y devuelve resultados paginados. Se pueden filtrar por año, país de nacimiento, nombre, categoría y sexo.")]
    public static async Task<PagedResult<NobelDto>> SearchNobelLaureates(
        HttpNobelService nobel,
        [Description("Año del premio (desde 1901).")]
        int? year = null,
        [Description("País de nacimiento del premio Nobel.")]
        string? country = null,
        [Description("Nombre completo o parte del nombre del premio Nobel.")]
        string? name = null,
        [Description("Categoría del premio, por ejemplo Physics, Chemistry o Peace.")]
        string? category = null,
        [Description("Sexo del premio Nobel, según los valores disponibles en los datos.")]
        string? sex = null,
        [Description("Número de página, empezando en 1.")]
        int page = 1,
        [Description("Número máximo de resultados por página (entre 1 y 100).")]
        int pageSize = 20)
    {
        ValidateSearchArguments(year, country, name, category, sex, page, pageSize);

        var query = new NobelQuery
        {
            Year = year,
            Country = Normalize(country),
            Name = Normalize(name),
            Category = Normalize(category),
            Sex = Normalize(sex),
            Page = page,
            PageSize = pageSize
        };

        return await nobel.GetAllAsync(query);
    }

    [McpServerTool(Name = "get_nobel_by_id", Title = "Consultar premio Nobel por ID", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Obtiene todos los datos de un premio Nobel a partir de su identificador. Devuelve null si no existe.")]
    public static async Task<NobelDto?> GetNobelById(HttpNobelService nobel,
        [Description("Identificador del registro Nobel.")] int id)
    {
        if (id <= 0)
        {
            throw new McpException("El identificador debe ser mayor que cero.");
        }

        return await nobel.GetByIdAsync(id);
    }

    private static void ValidateSearchArguments(int? year, string? country, string? name, string? category, string? sex, int page, int pageSize)
    {
        if (year is < 1901)
            throw new McpException("El año del premio debe ser 1901 o posterior.");

        if (page < 1)
            throw new McpException("La página debe ser mayor o igual que 1.");

        if (pageSize is < 1 or > 100)
            throw new McpException("El tamaño de página debe estar entre 1 y 100.");

        ValidateFilterLength(country, nameof(country));
        ValidateFilterLength(name, nameof(name));
        ValidateFilterLength(category, nameof(category));
        ValidateFilterLength(sex, nameof(sex));
    }

    private static void ValidateFilterLength(string? value, string parameterName)
    {
        if (value?.Length > 200)
        {
            throw new McpException($"El filtro '{parameterName}' no puede superar los 200 caracteres.");
        }
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
