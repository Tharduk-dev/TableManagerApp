namespace TableManager.Modelo;

public class NobelDto
{
    public int Id { get; set; }
    public int Year { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Prize { get; set; } = string.Empty;
    public string? Motivation { get; set; }
    public string PrizeShare { get; set; } = string.Empty;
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

    public (int Year, string Category, int LaureateId) GetImportKey()
    {
        return (Year, Category.Replace(" ", "").Trim().ToLowerInvariant(), LaureateId);
    }
}