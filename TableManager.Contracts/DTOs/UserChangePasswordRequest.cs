using System.ComponentModel.DataAnnotations;

namespace TableManager.Contracts.DTOs;

public class UserChangePasswordRequest
{
    [Required]
    public string CurrentPassword { get; set; } = string.Empty;
    
    [Required]
    [MinLength(12)]
    public string NewPassword { get; set; } = string.Empty;
}