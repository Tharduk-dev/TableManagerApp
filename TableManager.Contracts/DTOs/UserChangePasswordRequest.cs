using System.ComponentModel.DataAnnotations;

namespace TableManager.Contracts.DTOs;

/// <summary>
/// Petición de cambio de contraseña propia; el ID se recupera del JWT en la API
/// </summary>
public class UserChangePasswordRequest
{
    [Required]
    public string CurrentPassword { get; set; } = string.Empty;
    
    [Required]
    // Exigir una longitud mínima de 12 caracteres para la nueva contraseña
    [MinLength(12)]
    public string NewPassword { get; set; } = string.Empty;
}