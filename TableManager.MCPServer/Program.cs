using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using TableManager.Contracts.Enums;
using TableManager.Repositorio;
using TableManager.Repositorio.Data;
using TableManager.Repositorio.Interfaces;

var builder = Host.CreateApplicationBuilder(args);

//En stdio, stdout pertenece exclusivamente al protocolo MCP. Los logs van a stderr
builder.Logging.ClearProviders();
builder.Logging.AddConsole(options =>
{
    options.LogToStandardErrorThreshold = LogLevel.Trace;
});

var connectionString = builder.Configuration.GetConnectionString("MariaDB");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("No se ha configurado ConnectionStrings:MariaDB para el servidor MCP.");
}

var persistenceModeValue = builder.Configuration["Persistence:Mode"] ?? "Disconnected";
if (!Enum.TryParse<PersistenceMode>(persistenceModeValue, ignoreCase: true, out var persistenceMode) || !Enum.IsDefined(persistenceMode))
{
    throw new InvalidOperationException($"El modo de persistencia '{persistenceModeValue}' no es válido.");
}

//El servidor MCP utiliza el mismo contrato e implementaciones del repositorio que la API
if (persistenceMode == PersistenceMode.Disconnected)
{
    //En modo desconectado se carga una copia local de la tabla al iniciar el proceso MCP
    var disconnectedDao = new NobelDisconnectedDao(connectionString);
    disconnectedDao.LoadData();

    builder.Services.AddSingleton(disconnectedDao);
    builder.Services.AddSingleton<INobelDao>(serviceProvider =>
        serviceProvider.GetRequiredService<NobelDisconnectedDao>());
}
else
{
    builder.Services.AddDbContext<ApplicationDbContext>(options =>
        options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));

    builder.Services.AddScoped<NobelDao>();
    builder.Services.AddScoped<INobelDao>(serviceProvider =>
        serviceProvider.GetRequiredService<NobelDao>());
}

builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly();

await builder.Build().RunAsync();
