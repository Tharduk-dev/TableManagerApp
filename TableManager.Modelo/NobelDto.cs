namespace TableManager.Modelo;

/// <summary>
/// Modelo de un registro del dataset de premios Nobel.
/// Se utiliza tanto para persistencia como para el intercambio de datos entre la API y sus clientes
/// </summary>
public class NobelDto
{
    // Identificador interno único del registro; no debe confundirse con LaureateId
    public int Id { get; set; }
    
    public int Year { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Prize { get; set; } = string.Empty;
    public string? Motivation { get; set; }
    public string PrizeShare { get; set; } = string.Empty;
    
    // Identificador del galardonado en el dataset; puede aparecer en varios registros
    public int LaureateId { get; set; }
    public string LaureateType { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public DateTime? BirthDate { get; set; }
    public string? BirthCity { get; set; }
    public string? BirthCountry { get; set; }
    public string? Sex { get; set; }
    public string? OrganizationName { get; set; }
    public string? OrganizationCity { get; set; }
    public string? OrganizationCountry { get; set; }
    public DateTime? DeathDate { get; set; }
    public string? DeathCity { get; set; }
    public string? DeathCountry { get; set; }
    
    // Reutilizar los datos personales de un galardonado existente.
    public void CopyLaureateFrom(NobelDto source)
    {
        LaureateId = source.LaureateId;
        FullName = source.FullName;
        LaureateType = source.LaureateType;
        Sex = source.Sex;
        BirthDate = source.BirthDate;
        BirthCity = source.BirthCity;
        BirthCountry = source.BirthCountry;
        DeathDate = source.DeathDate;
        DeathCity = source.DeathCity;
        DeathCountry = source.DeathCountry;
    }

    // Construir la clave utilizada para detectar duplicados durante las importaciones
    // Normalizar la categoría para que espacios y mayúsculas no generen claves diferentes
    public (int Year, string Category, int LaureateId) GetImportKey()
    {
        return (Year, Category.Replace(" ", "").Trim().ToLowerInvariant(), LaureateId);
    }
    
    
}