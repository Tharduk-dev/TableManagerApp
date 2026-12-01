using System.Text;
using Newtonsoft.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Consola.Options;
using TableManager.Contracts.Routing;
using Spectre.Console;

namespace Consola;

class Program
{
    private static HttpClient Client = null!;
    private static string jwtToken = "";
    
    static async Task Main(string[] args)
    {
        
        var builder = Host.CreateApplicationBuilder(
            new HostApplicationBuilderSettings
            {
                Args = args,
                ContentRootPath = AppContext.BaseDirectory,
            });

        builder.Services.AddOptions<ApiOptions>()
            .Bind(builder.Configuration.GetSection(ApiOptions.SectionName))
            .Validate(o => Uri.TryCreate(
                    o.BaseUrl, UriKind.Absolute, out _),
                "Invalid BaseUrl")
            .ValidateOnStart();

        builder.Services.AddHttpClient("TableManager", (services, client) =>
        {
            var options = services.GetRequiredService<IOptions<ApiOptions>>().Value;
            client.BaseAddress = new Uri(options.BaseUrl);
        });
        
        using var host = builder.Build();
        
        Client = host.Services.GetRequiredService<IHttpClientFactory>().CreateClient("TableManager");
        
        
        
        
        
        
        
        
        while (true)
        {
            AnsiConsole.Clear();
            
            AnsiConsole.Write(
                new FigletText("TableManager")
                    .Centered()
                    .Color(Color.Cyan)
            );

            var opcion = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[bold]Menú principal[/]")
                    .HighlightStyle(new Style(Color.Cyan))
                    .AddChoices("Entrar", "Salir")
            );

            switch (opcion)
            {
                case "Entrar":
                    await Entrar();
                    break;
                case "Salir":
                    AnsiConsole.MarkupLine("[green]Hasta pronto[/]");
                    return;
            }


        }
    }

    private static async Task Entrar()
    {
        AnsiConsole.MarkupLine("[cyan]Autenticando...[/]");
        var autenticado = await Autenticar();

        if (!autenticado) return;
        if (string.IsNullOrEmpty(jwtToken))
        {
            AnsiConsole.MarkupLine("[yellow]No se ha obtenido un token válido[/]");
            return;
        }
        
        Client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", jwtToken);
        
        var response = await Client.GetAsync(Endpoints.Auth.CheckPath);
        if (response.IsSuccessStatusCode)
        {
            AnsiConsole.MarkupLine("[bold cyan]Bienvenido a TableManager[/]");
        }
        else
        {
            AnsiConsole.MarkupLine("[bold red]Error de autenticación[/]");
        }
    }
    
    private static async Task<bool> Autenticar()
    {
        var username = AnsiConsole.Ask<string>("[cyan]Nombre de usuario:[/]");
        var password = AnsiConsole.Prompt(
            new TextPrompt<string>("[cyan]Contraseña:[/]").Secret()
        );

        var credenciales = new { UserName = username, Password = password };
        string? json = JsonConvert.SerializeObject(credenciales);
        StringContent? data = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await Client.PostAsync(Endpoints.Auth.BasePath, data);
        if (response.IsSuccessStatusCode)
        {
            var result = await response.Content.ReadAsStringAsync();
            var tokenResponse = JsonConvert.DeserializeObject<dynamic>(result);
            if (tokenResponse == null) return false;
            jwtToken = tokenResponse.token;
            return true;
        }
        AnsiConsole.MarkupLine("[bold red]Error de autenticación[/]");
        return false;
    }
}