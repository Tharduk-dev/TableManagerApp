namespace TableManager.WPF.Models;

/// <summary>
/// Catálogo de valores categóricos utilizados en las vistas Nobel
/// </summary>
public static class NobelCatalog
{
    public sealed record Option(string Label, string Value);

    public static IReadOnlyList<Option> Categories { get; } =
    [
        new("Física", "Physics"),
        new("Química", "Chemistry"),
        new("Medicina", "Medicine"),
        new("Literatura", "Literature"),
        new("Paz", "Peace"),
        new("Economía", "Economics")
    ];

    public static IReadOnlyList<Option> Sexes { get; } =
    [
        new("Masculino", "Male"),
        new("Femenino", "Female")
    ];

    public static IReadOnlyList<Option> LaureateTypes { get; } =
    [
        new("Individual", "Individual"),
        new("Organización", "Organization")
    ];

    // Conservar valores existentes que no figuren en el catálogo.
    public static IEnumerable<Option> WithCurrent(IEnumerable<Option> options, string? current)
    {
        if (string.IsNullOrWhiteSpace(current) || options.Any(o => o.Value == current))
            return options;

        return options.Append(new Option(current, current));
    }
}