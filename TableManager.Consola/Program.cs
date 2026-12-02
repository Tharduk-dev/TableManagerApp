using System.Text;
using System.Net.Http.Json;
using Newtonsoft.Json;
using Spectre.Console;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Consola.Options;
using TableManager.Modelo;
using TableManager.Contracts.Enums;
using TableManager.Contracts.DTOs;
using TableManager.Contracts.Routing;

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
            await MenuAutenticado();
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

    private static async Task MenuAutenticado()
    {
        while (true)
        {
            AnsiConsole.Clear();
            AnsiConsole.Write(new FigletText("TableManager").Centered().Color(Color.Cyan));

            await MostrarEstadoPersistencia();

            var opcion = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[bold]Menú principal[/]")
                    .HighlightStyle(new Style(Color.Cyan))
                    .PageSize(15)
                    .AddChoices(
                        "Listar premios Nobel",
                        "Buscar por ID",
                        "Crear registro",
                        "Modificar registro",
                        "Eliminar registro",
                        "Cambiar modo de persistencia",
                        "Guardar cambios pendientes",
                        "Cerrar sesión"
                    ));

            switch (opcion)
            {
                case "Listar premios Nobel":
                    await ListarNobel();
                    break;

                case "Buscar por ID":
                    await BuscarNobel();
                    break;

                case "Crear registro":
                    await CrearNobel();
                    break;

                case "Modificar registro":
                    await ModificarNobel();
                    break;

                case "Eliminar registro":
                    await EliminarNobel();
                    break;

                case "Cambiar modo de persistencia":
                    await CambiarModoPersistencia();
                    break;

                case "Guardar cambios pendientes":
                    await GuardarCambios();
                    break;

                case "Cerrar sesión":
                    if (!await ConfirmarSalida()) continue;
                    jwtToken = string.Empty;
                    Client.DefaultRequestHeaders.Authorization = null;
                    return;
            }

            AnsiConsole.MarkupLine("\n[grey]Pulsa una tecla para continuar...[/]");
            Console.ReadKey(true);
        }
    }

    private static async Task<PersistenceMode> ObtenerModoPersistencia()
    {
        using var response = await Client.GetAsync(Endpoints.Persistence.GetModePath);
        response.EnsureSuccessStatusCode();
        var mode = await response.Content.ReadAsStringAsync();
        
        return Enum.Parse<PersistenceMode>(mode.Trim().Trim('"'), true);
    }

    private static async Task<bool> HayCambiosPendientes()
    {
        return await Client.GetFromJsonAsync<bool>(Endpoints.Persistence.HasChangesPath);
    }

    private static async Task MostrarEstadoPersistencia()
    {
        var mode = await ObtenerModoPersistencia();
        var color = mode == PersistenceMode.Connected ? "green" : "yellow";
        
        AnsiConsole.MarkupLine($"Modo de persistencia: [{color}]{mode}[/]");
        if (mode == PersistenceMode.Disconnected && await HayCambiosPendientes())
        {
            AnsiConsole.MarkupLine("[yellow]Hay cambios pendientes sin guardar[/]");
        }
        
        AnsiConsole.Write(new Rule());
    }

    private static async Task ListarNobel()
    {
        var nobelList = await Client.GetFromJsonAsync<List<NobelDto>>(Endpoints.Nobel.GetAllPath);
        
        if (nobelList is null || nobelList.Count == 0)
        {
            AnsiConsole.MarkupLine("[yellow]No existen registros[/]");
            return;
        }
        
        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("ID")
            .AddColumn("Año")
            .AddColumn("Nombre")
            .AddColumn("Categoría")
            .AddColumn("País");

        foreach (var nobel in nobelList)
        {
            table.AddRow(
                nobel.Id.ToString(),
                nobel.Year.ToString(),
                Markup.Escape(nobel.FullName),
                Markup.Escape(nobel.Category),
                Markup.Escape(nobel.BirthCountry ?? "-")
            );
        }
        
        AnsiConsole.Write(table);
        AnsiConsole.MarkupLine($"\n[cyan]Total de registros: {nobelList.Count}[/]");
    }

    private static async Task<bool> ConfirmarSalida()
    {
        var mode = await ObtenerModoPersistencia();
        
        if (mode != PersistenceMode.Disconnected) return true;
        if (!await HayCambiosPendientes()) return true;

        var opcion = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[yellow]Existen cambios pendientes. ¿Qué quieres hacer?[/]")
                .AddChoices(
                    "Guardar y salir",
                    "Salir sin guardar",
                    "Cancelar"
                )
            );

        switch (opcion)
        {
            case "Guardar y salir":
                return await GuardarCambios();
            case "Salir sin guardar":
                return true;
            default:
                return false;
        }
    }

    private static async Task<bool> GuardarCambios()
    {
        using var response = await Client.PostAsync(Endpoints.Persistence.SavePath, null);
        if (!response.IsSuccessStatusCode)
        {
            AnsiConsole.MarkupLine("[red]No se han podido guardar los cambios[/]");
            return false;
        }
        
        AnsiConsole.MarkupLine("[green]Cambios guardados correctamente[/]");
        return true;
    }

    private static async Task CambiarModoPersistencia()
    {
        var actual = await ObtenerModoPersistencia();
        var nuevo = actual == PersistenceMode.Connected 
            ? PersistenceMode.Disconnected : PersistenceMode.Connected;

        if (!AnsiConsole.Confirm($"¿Cambiar de {actual} a {nuevo}?"))
            return;
        var password = AnsiConsole.Prompt(new TextPrompt<string>("[cyan]Contraseña:[/]").Secret());
        var request = new ChangePersistenceRequest
        {
            Mode = nuevo,
            Password = password
        };

        using var response = await Client.PutAsJsonAsync(Endpoints.Persistence.ChangeModePath, request);
        if (!response.IsSuccessStatusCode)
        {
            AnsiConsole.MarkupLine($"[red]Error {response.StatusCode}[/]");
            return;
        }
        
        AnsiConsole.MarkupLine($"[green]Cambio a {nuevo} solicitado[/]");
    }

    private static async Task<NobelDto?> ObtenerNobel(int id)
    {
        using var response = await Client.GetAsync(Endpoints.Nobel.GetByIdPath(id));
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            AnsiConsole.MarkupLine("[yellow]Registro no encontrado[/]");
            return null;
        }

        response.EnsureSuccessStatusCode();
        
        return await response.Content.ReadFromJsonAsync<NobelDto>();
    }

    private static async Task BuscarNobel()
    {
        var id = AnsiConsole.Ask<int>("[cyan]ID del registro:[/]");
        var nobel = await ObtenerNobel(id);
        if (nobel is null) return;
        MostrarNobel(nobel);
    }

    private static void MostrarNobel(NobelDto nobel)
    {
        var Table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Campo")
            .AddColumn("Valor");

        foreach (var property in typeof(NobelDto).GetProperties())
        {
            var value = property.GetValue(nobel)?.ToString() ?? "-";
            Table.AddRow(property.Name, Markup.Escape(value));
        }
        
        AnsiConsole.Write(Table);
    }
    
    private static async Task CrearNobel()
    {
        var nobel = SolicitarDatosNobel();

        if (!AnsiConsole.Confirm("¿Crear registro?"))
            return;

        using var response = await Client.PostAsJsonAsync(Endpoints.Nobel.CreatePath, nobel);

        if (!response.IsSuccessStatusCode)
        {
            AnsiConsole.MarkupLine($"[red]Error: {response.StatusCode}[/]");
            return;
        }

        var creado = await response.Content.ReadFromJsonAsync<NobelDto>();

        AnsiConsole.MarkupLine($"[green]Registro creado con ID: {creado?.Id}[/]");
    }
    
    private static async Task ModificarNobel()
    {
        var id = AnsiConsole.Ask<int>("[cyan]ID del registro:[/]");
        var nobel = await ObtenerNobel(id);
        if (nobel is null) return;

        SolicitarDatosNobel(nobel);
        if (!AnsiConsole.Confirm("¿Guardar modificaciones?"))
            return;

        using var response = await Client.PutAsJsonAsync(Endpoints.Nobel.UpdatePath(id), nobel);
        if (!response.IsSuccessStatusCode)
        {
            AnsiConsole.MarkupLine($"[red]Error: {response.StatusCode}[/]");
            return;
        }

        AnsiConsole.MarkupLine("[green]Registro actualizado[/]");
    }
    
    private static async Task EliminarNobel()
    {
        var id = AnsiConsole.Ask<int>("[cyan]ID del registro:[/]");
        var nobel = await ObtenerNobel(id);
        if (nobel is null) return;

        MostrarNobel(nobel);
        if (!AnsiConsole.Confirm("[red]¿Eliminar este registro?[/]", false))
            return;

        using var response = await Client.DeleteAsync(Endpoints.Nobel.DeletePath(id));
        if (!response.IsSuccessStatusCode)
        {
            AnsiConsole.MarkupLine($"[red]Error: {response.StatusCode}[/]");
            return;
        }

        AnsiConsole.MarkupLine("[green]Registro eliminado[/]");
    }
    
    private static NobelDto SolicitarDatosNobel(NobelDto? nobel = null)
    {
        nobel ??= new NobelDto();

        nobel.FullName = SolicitarTexto("Nombre", nobel.FullName);
        nobel.Year = AnsiConsole.Ask<int>("Año:", nobel.Year);
        nobel.Category = SolicitarTexto("Categoría", nobel.Category);
        nobel.Prize = SolicitarTexto("Premio", nobel.Prize);
        nobel.PrizeShare = SolicitarTexto("Participación", nobel.PrizeShare);
        nobel.LaureateId = AnsiConsole.Ask<int>("Laureate ID:", nobel.LaureateId);
        nobel.LaureateType = SolicitarTexto("Tipo", nobel.LaureateType);

        nobel.Motivation = SolicitarTexto("Motivación", nobel.Motivation);
        nobel.BirthDate = SolicitarFecha("Fecha de nacimiento", nobel.BirthDate);
        nobel.BirthCity = SolicitarTexto("Ciudad de nacimiento", nobel.BirthCity);
        nobel.BirthCountry = SolicitarTexto("País de nacimiento", nobel.BirthCountry);
        nobel.Sex = SolicitarTexto("Sexo", nobel.Sex);

        nobel.OrganizationName = SolicitarTexto("Organización", nobel.OrganizationName);
        nobel.OrganizationCity = SolicitarTexto("Ciudad de organización", nobel.OrganizationCity);
        nobel.OrganizationCountry = SolicitarTexto("País de organización", nobel.OrganizationCountry);

        nobel.DeathDate = SolicitarFecha("Fecha de fallecimiento", nobel.DeathDate);
        nobel.DeathCity = SolicitarTexto("Ciudad de fallecimiento", nobel.DeathCity);
        nobel.DeathCountry = SolicitarTexto("País de fallecimiento", nobel.DeathCountry);

        return nobel;
    }
    
    private static string SolicitarTexto( string label, string? value = null)
    {
        return AnsiConsole.Prompt(
            new TextPrompt<string>($"[cyan]{label}:[/]")
                .AllowEmpty()
                .DefaultValue(value ?? string.Empty)
        );
    }
    
    private static DateTime? SolicitarFecha(
        string label,
        DateTime? value = null)
    {
        var result = AnsiConsole.Prompt(
            new TextPrompt<string>( $"[cyan]{label} (yyyy-MM-dd):[/]" )
                .AllowEmpty()
                .DefaultValue(value?.ToString("yyyy-MM-dd") ?? "")
                .Validate(input =>
                {
                    if (string.IsNullOrWhiteSpace(input))
                        return ValidationResult.Success();

                    return DateTime.TryParseExact(
                        input,
                        "yyyy-MM-dd",
                        System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None,
                        out _
                    )
                        ? ValidationResult.Success()
                        : ValidationResult.Error("[red]Fecha no válida[/]");
                })
        );

        return string.IsNullOrWhiteSpace(result)
            ? null
            : DateTime.ParseExact(
                result,
                "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture
            );
    }
}