using System.ComponentModel.DataAnnotations;

namespace TableManager.Contracts.DTOs;

/// <summary>
/// Agrupa los filtros opcionales y los parámetros de paginación de las consultas de premios Nobel
/// </summary>
public class NobelQuery
{
    // Los filtros nulos no restringen la consulta. El primer año de los Nobel es 1901
    [Range(1901, int.MaxValue)]
    public int? Year { get; set; }
    public string? Country { get; set; }
    public string? Name { get; set; }
    public string? Category { get; set; }
    public string? Sex { get; set; }
    
    // La numeración de páginas comienza en 1
    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;
    
    // Limitar el tamaño de página para evitar respuestas excesivamente grandes
    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}