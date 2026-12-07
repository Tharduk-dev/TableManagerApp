
using System.ComponentModel.DataAnnotations;

namespace TableManager.Contracts.DTOs;

public class ChatRequest
{
    [Required]
    [StringLength(4000, MinimumLength = 1)]
    public string Message { get; set; } = string.Empty;
}
