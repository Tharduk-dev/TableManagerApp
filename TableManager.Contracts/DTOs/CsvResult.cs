namespace TableManager.Contracts.DTOs;

/// <summary>
/// Resultado de la validación o importación de un CSV
/// </summary>
/// <param name="Count">Número de registros validados o importados, según la operación</param>
public record CsvResult(int Count);