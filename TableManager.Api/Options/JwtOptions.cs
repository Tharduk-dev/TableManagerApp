namespace TableManager.Api.Options;

/// <summary>
/// Configuración tipada del emisor, destinatario y clave de firma de los JWT
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    
    // Clave simétrica de firma; se debe proporcionar mediante secretos o variables de entorno
    public string Key { get; set; } = string.Empty;
}