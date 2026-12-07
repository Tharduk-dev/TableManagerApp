using System.ComponentModel.DataAnnotations;

namespace TableManager.Contracts.DTOs;

public class UserChangeStatusRequest
{
    [Required]
    public bool? IsActive { get; set; }

    [Required]
    public string CurrentPassword { get; set; } = string.Empty;
}