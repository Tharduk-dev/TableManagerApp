using TableManager.Contracts.Enums;

namespace TableManager.Repositorio.Options;

public class PersistenceOptions
{
    public const string SectionName = "Persistence";

    public PersistenceMode Mode { get; set; } = PersistenceMode.Connected;
}