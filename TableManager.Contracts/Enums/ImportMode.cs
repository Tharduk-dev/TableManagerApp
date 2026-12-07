namespace TableManager.Contracts.Enums;

/// <summary>
/// Modos disponibles para importar los registros de un CSV
/// </summary>
public enum ImportMode
{
    // Añadir los registros cuyas claves de importación no existen
    Incremental,
    
    // Sustituir los registros existentes por los del fichero
    Replace
}