namespace TableManager.Contracts.DTOs;

/// <summary>
/// Resultado genérico de una consulta paginada, con los datos necesarios para navegar entre páginas
/// </summary>
/// <param name="Items">Registros de la página solicitada</param>
/// <param name="Page">Número de página actual</param>
/// <param name="PageSize">Tamaño de página solicitado</param>
/// <param name="TotalCount">Número total de registros que cumplen los filtros</param>
public record PagedResult<T>(
    List<T> Items,
    int Page,
    int PageSize,
    int TotalCount
)
{
    // Calcular las páginas necesarias redondeando hacia arriba; los indicadores sirven para navegar
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;
};