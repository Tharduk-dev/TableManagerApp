namespace TableManager.Api.Options;

/// <summary>
/// Configuración tipada del usuario inicial.
/// Solo se utiliza para crear la primera cuenta cuando la tabla de usuarios está vacía
/// </summary>
public class BootstrapUserOptions
{
    public const string SectionName = "BootstrapUser";
    
    public string UserName { get; set; } = string.Empty;
    
    // Contraseña inicial obtenida de la configuración; no debe publicarse con el código.
    public string Password { get; set; } = string.Empty;
}