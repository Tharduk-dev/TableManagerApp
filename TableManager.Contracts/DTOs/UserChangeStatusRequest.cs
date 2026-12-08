using System.ComponentModel.DataAnnotations;

namespace TableManager.Contracts.DTOs;

/// <summary>
/// Petición de activación o desactivación de una cuenta, confirmada con la contraseña actual
/// </summary>
public class UserChangeStatusRequest
{
    // El bool anulable permite distinguir false de un valor no enviado
    [Required]
    public bool? IsActive { get; set; }

    [Required]
    public string CurrentPassword { get; set; } = string.Empty;
}