namespace TableManager.Api.Options;

public class BootsrapUserOptions
{
    public const string SectionName = "BootstrapUser";
    
    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}