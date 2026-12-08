namespace TableManager.ApiClient.Options;

/// <summary>
/// Configuración tipada de la dirección base de la API utilizada por los clientes
/// </summary>
public sealed class ApiOptions
{
    public const string SectionName = "Api";
    
    public string BaseUrl { get; set; } = string.Empty;
}