using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TableManager.Repositorio;
using TableManager.Repositorio.Data;
using TableManager.Repositorio.Interfaces;
using TableManager.Repositorio.Options;
using TableManager.Repositorio.Services;
using TableManager.Contracts.Enums;

namespace TableManager.Api.Extensions;

/// <summary>
/// Configura las dependencias de persistencia y conecta el servicio con las opciones
/// para permitir cambiar de modo sin reiniciar la API.
/// </summary>
public static class PersistenceExtensions
{
    // Registrar los servicios, las opciones y las implementaciones de acceso a datos
    public static IServiceCollection AddPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Obtener la cadena de conexión y detener el arranque si no está configurada
        var connectionString = configuration.GetConnectionString("MariaDB");
        if (string.IsNullOrWhiteSpace(connectionString)) 
            throw new InvalidOperationException("La cadena de conexión MariaDB no está configurada");

        // Aplicar el patrón Options al modo inicial y validar que pertenece al enum
        services.AddOptions<PersistenceOptions>()
            .Bind(configuration.GetRequiredSection(PersistenceOptions.SectionName))
            .Validate(o =>
                    Enum.IsDefined(o.Mode),
                "Modo de persistencia desconocido"
            )
            .ValidateOnStart();
        
        // Mantener una única instancia que conserve el modo activo durante la ejecución
        services.AddSingleton<PersistenceService>();

        // Registrar el contexto de Entity Framework configurado para MariaDB
        services.AddDbContext<ApplicationDbContext>(options => 
            options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString))
        );
        
        // Mantener un único DAO desconectado para conservar el mismo DataSet entre peticiones
        services.AddSingleton<NobelDisconnectedDao>(_ => new NobelDisconnectedDao(connectionString));
        
        // Los usuarios siempre utilizan la persistencia conectada
        services.AddScoped<IUserDao, UserDao>();
        
        // El DAO conectado de Nobel se crea por ámbito de petición
        services.AddScoped<NobelDao>();
        
        // Resolver INobelDao según el modo activo al crear el ámbito de la petición
        // Los consumidores no necesitan saber qué implementación reciben (Open/Closed)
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
        // Recuperar el servicio singleton y el monitor de la configuración tipada
        var persistenceService = app.Services.GetRequiredService<PersistenceService>();
        var options = app.Services.GetRequiredService<IOptionsMonitor<PersistenceOptions>>();
        var logger = app.Services.GetRequiredService<ILogger<PersistenceService>>();
        
        // Aplicar el modo inicial antes de atender peticiones
        persistenceService.ChangeMode(options.CurrentValue.Mode);

        // Reaccionar a cambios en la configuración efectiva durante la ejecución
        // Si el modo ya está activo, ChangeMode no repite la transición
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
        
        // Liberar la suscripción al detener la aplicación
        app.Lifetime.ApplicationStopped.Register(() => suscription?.Dispose());
    }
}