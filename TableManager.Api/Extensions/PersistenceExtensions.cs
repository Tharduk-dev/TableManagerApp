using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TableManager.Repositorio;
using TableManager.Repositorio.Data;
using TableManager.Repositorio.Interfaces;
using TableManager.Repositorio.Options;
using TableManager.Contracts.Enums;
using TableManager.Api.Services;

namespace TableManager.Api.Extensions;

public static class PersistenceExtensions
{
    public static IServiceCollection AddPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("MariaDB")
            ?? throw new InvalidOperationException("MariaDB not found");

        services.AddOptions<PersistenceOptions>()
            .Bind(configuration.GetRequiredSection(PersistenceOptions.SectionName))
            .Validate(o =>
                    Enum.IsDefined(o.Mode),
                "Modo de persistencia desconocido"
            )
            .ValidateOnStart();

        services.AddDbContext<ApplicationDbContext>(options => 
            options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString))
        );
        
        services.AddScoped<NobelDao>();
        services.AddSingleton<NobelDisconnectedDao>(_ => new NobelDisconnectedDao(connectionString));
        services.AddScoped<INobelDao>(provider =>
        {
            var options = provider.GetRequiredService<IOptionsMonitor<PersistenceOptions>>().CurrentValue;
            return options.Mode switch
            {
                PersistenceMode.Connected => provider.GetRequiredService<NobelDao>(),
                PersistenceMode.Disconnected => provider.GetRequiredService<NobelDisconnectedDao>(),
                _ => throw new InvalidOperationException("Modo de persistencia no soportado")
            };
        });
        
        return services;
    }
}