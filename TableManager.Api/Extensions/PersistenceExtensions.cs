using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TableManager.Repositorio;
using TableManager.Repositorio.Data;
using TableManager.Repositorio.Interfaces;
using TableManager.Repositorio.Options;
using TableManager.Repositorio.Services;
using TableManager.Contracts.Enums;

namespace TableManager.Api.Extensions;

public static class PersistenceExtensions
{
    public static IServiceCollection AddPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("MariaDB");
            
        if (string.IsNullOrWhiteSpace(connectionString)) 
            throw new InvalidOperationException("La cadena de conexión MariaDB no está configurada");

        services.AddOptions<PersistenceOptions>()
            .Bind(configuration.GetRequiredSection(PersistenceOptions.SectionName))
            .Validate(o =>
                    Enum.IsDefined(o.Mode),
                "Modo de persistencia desconocido"
            )
            .ValidateOnStart();
        services.AddSingleton<PersistenceService>();

        services.AddDbContext<ApplicationDbContext>(options => 
            options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString))
        );
        
        services.AddSingleton<NobelDisconnectedDao>(_ => new NobelDisconnectedDao(connectionString));
        
        services.AddScoped<IUserDao, UserDao>();
        services.AddScoped<NobelDao>();
        services.AddScoped<INobelDao>(provider =>
        {
            var persistenceService = provider.GetRequiredService<PersistenceService>();

            return persistenceService.ActiveMode switch
            {
                PersistenceMode.Connected => provider.GetRequiredService<NobelDao>(),
                PersistenceMode.Disconnected => provider.GetRequiredService<NobelDisconnectedDao>(),
                _ => throw new InvalidOperationException("Modo de persistencia desconocido")
            };
        });
        
        return services;
    }
    
    // Conectar IOptionsMonitor con PersistenceService
    public static void UsePersistence(this WebApplication app)
    {
        var persistenceService = app.Services.GetRequiredService<PersistenceService>();
        var options = app.Services.GetRequiredService<IOptionsMonitor<PersistenceOptions>>();
        var logger = app.Services.GetRequiredService<ILogger<PersistenceService>>();
        
        persistenceService.ChangeMode(options.CurrentValue.Mode);

        var suscription = options.OnChange(configuration =>
        {
            try
            {
                persistenceService.ChangeMode(configuration.Mode);
                logger.LogInformation("Modo de persistencia activo: {Mode}", persistenceService.ActiveMode);
            }
            catch (Exception e)
            {
                logger.LogError(e, "No se ha podido cambiar el modo de persistencia");
            }
        });
        
        app.Lifetime.ApplicationStopped.Register(() => suscription?.Dispose());
    }
}