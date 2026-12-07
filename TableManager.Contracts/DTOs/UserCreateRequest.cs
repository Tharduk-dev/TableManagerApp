using System.ComponentModel.DataAnnotations;

namespace TableManager.Contracts.DTOs;

/// <summary>
/// Datos para crear una cuenta. Incluye la contraseña de la nueva cuenta y la del usuario que autoriza la operación
/// </summary>
public class UserCreateRequest
{
    [Required]
    // Validar la longitud del nombre de usuario
    [StringLength(100, MinimumLength = 3)]
    public string UserName { get; set; } = string.Empty;
    
    [Required]
    // Exigir al menos 12 caracteres para la nueva contraseña
    [MinLength(12)]
    public string Password { get; set; } = string.Empty;
    
    [Required]
    // Contraseña actual del usuario autenticado, no la del usuario que se está creando
    public string CurrentPassword { get; set; } = string.Empty;
}