using System.ComponentModel.DataAnnotations;

namespace TableManager.Contracts.DTOs;

public class UserCreateRequest
{
    [Required]
    [StringLength(100, MinimumLength = 3)]
    public string UserName { get; set; } = string.Empty;
    
    [Required]
    [MinLength(12)]
    public string Password { get; set; } = string.Empty;
    
    [Required]
    public string CurrentPassword { get; set; } = string.Empty;
}