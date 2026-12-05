using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Spectre.Console;
using TableManager.Modelo;
using TableManager.Contracts.Enums;
using TableManager.ApiClient.Options;
using TableManager.ApiClient.Services;


namespace Consola;

class Program
{
    private static string _jwtToken = "";
    private static HttpClient _client = null!;
    
    private static HttpAuthService _auth = null!;
    private static HttpNobelService _nobel = null!;
    private static HttpPersistenceService _persistence = null!;
    
    static async Task Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(
            new HostApplicationBuilderSettings { Args = args, ContentRootPath = AppContext.BaseDirectory}
        );

        builder.Services.AddOptions<ApiOptions>()
            .Bind(builder.Configuration.GetSection(ApiOptions.SectionName))
            .Validate(o => Uri.TryCreate( o.BaseUrl, UriKind.Absolute, out _),"Invalid BaseUrl")
            .ValidateOnStart();

        builder.Services.AddHttpClient("TableManager", (services, client) =>
        {
            var options = services.GetRequiredService<IOptions<ApiOptions>>().Value;
            client.BaseAddress = new Uri(options.BaseUrl);
        });
        
        using var host = builder.Build();
        
        _client = host.Services.GetRequiredService<IHttpClientFactory>().CreateClient("TableManager");
        _auth = new HttpAuthService(_client);
        _nobel = new HttpNobelService(_client);
        _persistence = new HttpPersistenceService(_client);
        
        // CONSOLA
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

        if (!await Autenticar()) return;
        if (string.IsNullOrEmpty(_jwtToken))
        {
            AnsiConsole.MarkupLine("[yellow]No se ha obtenido un token válido[/]");
            return;
        }

        if (await _auth.CheckAsync(_jwtToken))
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
        
        var token = await _auth.LoginAsync(username, password);
        
        if (token is null)
        {
            AnsiConsole.MarkupLine("[bold red]Error de autenticación[/]");
            return false;
        }
        _jwtToken = token;
        return true;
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
                        "Deshacer último cambio",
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
                case "Deshacer último cambio":
                    await DeshacerUltimoCambio();
                    break;
                case "Cerrar sesión":
                    if (!await ConfirmarSalida()) continue;
                    _jwtToken = string.Empty;
                    _auth.Logout();
                    return;
            }

            AnsiConsole.MarkupLine("\n[grey]Pulsa una tecla para continuar...[/]");
            Console.ReadKey(true);
        }
    }
    
    // PERSISTENCIA
    private static async Task<PersistenceMode> ObtenerModoPersistencia()
    {
        return await _persistence.GetModeAsync();
    }
    
    private static async Task<bool> HayCambiosPendientes()
    {
        return await _persistence.HasChangesAsync();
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
    
    private static async Task CambiarModoPersistencia()
    {
        var actual = await ObtenerModoPersistencia();
        var nuevo = actual == PersistenceMode.Connected 
            ? PersistenceMode.Disconnected : PersistenceMode.Connected;

        if (!AnsiConsole.Confirm($"¿Cambiar de {actual} a {nuevo}?"))
            return;
        
        var password = AnsiConsole.Prompt(new TextPrompt<string>("[cyan]Contraseña:[/]").Secret());
        using var response = await _persistence.ChangeModeAsync(nuevo, password);
        
        if (!response.IsSuccessStatusCode)
        {
            AnsiConsole.MarkupLine($"[red]Error {response.StatusCode}[/]");
            return;
        }
        
        AnsiConsole.MarkupLine($"[green]Cambio a {nuevo} solicitado[/]");
    }
    
    private static async Task<bool> GuardarCambios()
    {
        if (!await _persistence.SaveAsync())
        {
            AnsiConsole.MarkupLine("[red]No se han podido guardar los cambios[/]");
            return false;
        }
        
        AnsiConsole.MarkupLine("[green]Cambios guardados correctamente[/]");
        return true;
    }

    private static async Task DeshacerUltimoCambio()
    {
        if (await ObtenerModoPersistencia() != PersistenceMode.Disconnected)
        {
            AnsiConsole.MarkupLine("[yellow]Solo disponible en modo desconectado[/]");
            return;
        }
        
        if (!AnsiConsole.Confirm("[yellow]¿Deshacer el último cambio? No podrás rehacerlo[/]", false))
            return;

        using var response = await _persistence.UndoLastChangeAsync();
        
        if (response.IsSuccessStatusCode)
            AnsiConsole.MarkupLine("[green]Cambio revertido correctamente[/]");
        else if (response.StatusCode == System.Net.HttpStatusCode.Conflict)
            AnsiConsole.MarkupLine("[yellow]No hay operaciones a deshacer[/]");
        else
            AnsiConsole.MarkupLine("[red]Error al deshacer el cambio[/]");
    }
    
    // NOBEL

    private static async Task ListarNobel()
    {
        var nobelList = await _nobel.GetAllAsync();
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

    private static async Task<NobelDto?> ObtenerNobel(int id)
    {
        var nobel = await _nobel.GetByIdAsync(id);
        if (nobel is null)
            AnsiConsole.MarkupLine("[yellow]Registro no encontrado[/]");

        return nobel;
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
        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("Campo")
            .AddColumn("Valor");

        foreach (var property in typeof(NobelDto).GetProperties())
        {
            var value = property.GetValue(nobel)?.ToString() ?? "-";
            table.AddRow(property.Name, Markup.Escape(value));
        }
        
        AnsiConsole.Write(table);
    }
    
    private static async Task CrearNobel()
    {
        var nobel = SolicitarDatosNobel();
        if (!AnsiConsole.Confirm("¿Crear registro?"))
            return;

        var result = await _nobel.CreateAsync(nobel);

        if (!result.Success)
        {
            AnsiConsole.MarkupLine($"[red]Error: {result.HttpStatusCode}[/]");
            return;
        }

        AnsiConsole.MarkupLine($"[green]Registro creado con ID: {result.Created?.Id}[/]");
    }
    
    private static async Task ModificarNobel()
    {
        var id = AnsiConsole.Ask<int>("[cyan]ID del registro:[/]");
        var nobel = await ObtenerNobel(id);
        if (nobel is null) return;

        SolicitarDatosNobel(nobel);
        if (!AnsiConsole.Confirm("¿Guardar modificaciones?"))
            return;

        using var response = await _nobel.UpdateAsync(id, nobel);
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

        using var response = await _nobel.DeleteAsync(id);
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
    
    
    
    // SALIDA
    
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
}