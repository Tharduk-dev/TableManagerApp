using System.Net.Http.Headers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;
using TableManager.ApiClient.Services;

var builder = Host.CreateApplicationBuilder(args);

//En stdio, stdout pertenece exclusivamente al protocolo MCP. Los logs van a stderr
builder.Logging.ClearProviders();
builder.Logging.AddConsole(options =>
{
    options.LogToStandardErrorThreshold = LogLevel.Trace;
});

// El proceso MCP consulta la API local con el JWT de la petición que lo inició.
var baseUrl = builder.Configuration["Api:BaseUrl"];
var accessToken = builder.Configuration["Api:AccessToken"];

if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var apiUri)
    || (apiUri.Scheme != Uri.UriSchemeHttp && apiUri.Scheme != Uri.UriSchemeHttps)
    || !apiUri.IsLoopback || apiUri.AbsolutePath != "/"
    || apiUri.UserInfo.Length != 0 || apiUri.Query.Length != 0 || apiUri.Fragment.Length != 0)
    throw new InvalidOperationException("Api:BaseUrl debe ser la URL local de la API.");

if (string.IsNullOrWhiteSpace(accessToken))
    throw new InvalidOperationException("Falta el JWT de la petición de chat.");

builder.Services.AddSingleton<HttpClient>(_ =>
{
    var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
    {
        BaseAddress = apiUri
    };
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
    return client;
});

builder.Services.AddSingleton<HttpNobelService>();

builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly();

await builder.Build().RunAsync();
