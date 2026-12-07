namespace TableManager.Modelo;

/// <summary>
/// Entidad de usuario almacenada en la base de datos. Para las respuestas públicas se utiliza UserDto
/// </summary>
public class User
{
    public int Id { get; set; }
    public string UserName { get; set; } = string.Empty;
    
    // Hash de la contraseña; no almacenar ni exponer la contraseña original
    public string PasswordHash { get; set; } = string.Empty;
    
    // Permite desactivar una cuenta sin eliminarla físicamente
    public bool IsActive { get; set; } = true;
}