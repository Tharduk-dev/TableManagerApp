using System.ComponentModel.DataAnnotations;

namespace TableManager.Contracts.DTOs;

public class NobelQuery
{
    [Range(1901, int.MaxValue)]
    public int? Year { get; set; }
    public string? Country { get; set; }
    public string? Name { get; set; }
    public string? Category { get; set; }
    public string? Sex { get; set; }
    
    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;
    
    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}