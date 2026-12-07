using System.ComponentModel.DataAnnotations;
using TableManager.Contracts.Enums;

namespace TableManager.Contracts.DTOs;

/// <summary>
/// Datos necesarios para cambiar el modo de persistencia desde un cliente
/// </summary>
public class ChangePersistenceRequest
{
    // El modo debe estar presente; se utiliza un enum anulable para detectar su ausencia
    [Required]
    public PersistenceMode? Mode { get; set; }

    // Contraseña del usuario autenticado para confirmar la operación
    [Required] 
    public string Password { get; set; } = string.Empty;
}