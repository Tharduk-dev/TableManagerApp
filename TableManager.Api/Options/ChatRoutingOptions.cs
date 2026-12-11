using TableManager.Contracts.Enums;
namespace TableManager.Api.Options;

public class ChatRoutingOptions
{
    public const string SectionName = "ChatRouting";

    public ChatRoutingMode Mode { get; set; } = ChatRoutingMode.Hybrid;
}
