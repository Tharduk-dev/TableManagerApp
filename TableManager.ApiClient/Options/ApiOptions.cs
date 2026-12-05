namespace TableManager.ApiClient.Options;

public sealed class ApiOptions
{
    public const string SectionName = "Api";
    
    public string BaseUrl { get; set; } = string.Empty;
}