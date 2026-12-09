using TableManager.Contracts.Enums;
namespace TableManager.Api.Options;

public class ChatRoutingOptions
{
    public const string SectionName = "ChatRouting";
    public const string FileName = "appsettings.ChatRouting.json";

    public ChatRoutingMode Mode { get; set; } = ChatRoutingMode.Hybrid;
}
