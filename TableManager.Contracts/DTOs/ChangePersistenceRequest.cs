using System.ComponentModel.DataAnnotations;
using TableManager.Contracts.Enums;

namespace TableManager.Contracts.DTOs;

public class ChangePersistenceRequest
{
    [Required]
    public PersistenceMode? Mode { get; set; }

    [Required] 
    public string Password { get; set; } = string.Empty;
}