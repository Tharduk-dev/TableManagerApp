using TableManager.Contracts.Enums;

namespace TableManager.Repositorio.Options;

/// <summary>
/// Configuración tipada del modo inicial de persistencia, que puede monitorizarse mediante IOptionsMonitor
/// </summary>
public class PersistenceOptions
{
    public const string SectionName = "Persistence";

    // Valor predeterminado si no se configura otro modo
    public PersistenceMode Mode { get; set; } = PersistenceMode.Connected;
}