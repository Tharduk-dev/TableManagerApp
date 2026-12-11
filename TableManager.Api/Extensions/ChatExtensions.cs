using TableManager.Api.Options;

namespace TableManager.Api.Extensions;

public static class ChatExtensions
{
    public static IServiceCollection AddChatRouting(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        services.AddOptions<ChatRoutingOptions>()
            .Bind(configuration.GetSection(ChatRoutingOptions.SectionName))
            .Validate(o => Enum.IsDefined(o.Mode), "Modo de enrutamiento desconocido")
            .ValidateOnStart();
        
        return services;
    }
    
}