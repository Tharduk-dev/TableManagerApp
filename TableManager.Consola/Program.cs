using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using Spectre.Console;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using TableManager.Modelo;
using TableManager.Contracts.Enums;
using TableManager.ApiClient.Options;
using TableManager.ApiClient.Services;
using TableManager.Contracts.DTOs;

namespace Consola;

class Program
{
    private static string _jwtToken = "";
    private static HttpClient _client = null!;
    
    private static HttpAuthService _auth = null!;
    private static HttpUserService _user = null!;
    private static HttpNobelService _nobel = null!;
    private static HttpPersistenceService _persistence = null!;
    private static HttpChatService _chat = null!;

    static async Task Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(
            new HostApplicationBuilderSettings { Args = args, ContentRootPath = AppContext.BaseDirectory}
        );

        builder.Services.AddOptions<ApiOptions>()
            .Bind(builder.Configuration.GetRequiredSection(ApiOptions.SectionName))
            .Validate(o => Uri.TryCreate( o.BaseUrl, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps),"Invalid BaseUrl")
            .ValidateOnStart();

        builder.Services.AddHttpClient("TableManager", (services, client) =>
        {
            var options = services.GetRequiredService<IOptions<ApiOptions>>().Value;
            client.BaseAddress = new Uri(options.BaseUrl);
        });
        
        using var host = builder.Build();
        await host.StartAsync();
        
        _client = host.Services.GetRequiredService<IHttpClientFactory>().CreateClient("TableManager");
        _auth = new HttpAuthService(_client);
        _user = new HttpUserService(_client);
        _nobel = new HttpNobelService(_client);
        _persistence = new HttpPersistenceService(_client);
        _chat = new HttpChatService(_client);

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
                    await host.StopAsync();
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
                        "Chat con IA",
                        "Crear registro",
                        "Modificar registro",
                        "Eliminar registro",
                        "Cambiar modo de persistencia",
                        "Guardar cambios pendientes",
                        "Deshacer último cambio",
                        "Importar CSV",
                        "Gestión de usuarios",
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

                case "Chat con IA":
                    await Chat();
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
                case "Importar CSV":
                    await ImportarCsv();
                    break;
                case "Gestión de usuarios":
                    await MenuUsuarios();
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
            var error = await response.Content.ReadAsStringAsync();
            AnsiConsole.MarkupLine($"[red]Error {response.StatusCode}[/]");
            AnsiConsole.MarkupLine($"[red]{Markup.Escape(error)}[/]");
            
            var active = await ObtenerModoPersistencia();
            AnsiConsole.MarkupLine($"[yellow]Modo activo: {active}[/]");
            return;
        }
        
        AnsiConsole.MarkupLine($"[green]Modo de persistencia cambiado a {nuevo}[/]");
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
        var query = new NobelQuery();

        while (true)
        {
            AnsiConsole.Clear();
            AnsiConsole.MarkupLine("[bold cyan]Listado de premios Nobel[/]");
            MostrarFiltros(query);
            AnsiConsole.WriteLine();
            
            var result = await _nobel.GetAllAsync(query);
            if (result.Items.Count == 0)
                AnsiConsole.MarkupLine("[yellow]No existen resultados[/]");
            else
            {
                var table = new Table()
                    .Border(TableBorder.Rounded)
                    .AddColumn("ID")
                    .AddColumn("Año")
                    .AddColumn("Nombre")
                    .AddColumn("Categoría")
                    .AddColumn("País");

                foreach (var nobel in result.Items)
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
                AnsiConsole.MarkupLine($"[cyan]Página {result.Page} de {result.TotalPages}[/]");
            }

            AnsiConsole.MarkupLine($"[cyan]Total de resultados_ {result.TotalCount}[/]");

            var choices = new List<string>();
            if (result.HasNext) choices.Add("Página siguiente");
            if (result.HasPrevious) choices.Add("Página anterior");
            choices.AddRange([
                "Cambiar filtros",
                "Quitar filtros",
                "Cambiar tamaño de página",
                "Volver"
            ]);

            var option = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[bold]Opciones[/]")
                    .HighlightStyle(new Style(Color.Cyan))
                    .AddChoices(choices)
            );

            switch (option)
            {
                case "Página siguiente":
                    query.Page++;
                    break;
                case "Página anterior":
                    query.Page--;
                    break;
                case "Cambiar filtros":
                    SolicitarFiltros(query);
                    break;
                case "Quitar filtros":
                    query = new NobelQuery { PageSize = query.PageSize };
                    break;
                case "Cambiar tamaño de página":
                    query.PageSize = AnsiConsole.Prompt(
                        new TextPrompt<int>("Registros por página:")
                            .DefaultValue(query.PageSize)
                            .Validate(size =>
                                size is >= 1 and <= 100
                                    ? ValidationResult.Success()
                                    : ValidationResult.Error("Entre 1 y 100")
                            )
                    );

                    query.Page = 1;
                    break;
                case "Volver":
                    return;
            }
        }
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

    private static string? SolicitarFiltro(string question, string hint)
    {
        var value = AnsiConsole.Prompt(
            new TextPrompt<string>($"[cyan]{question}[/] [grey]{hint}[/]").AllowEmpty()).Trim();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static void SolicitarFiltros(NobelQuery query)
    {
        AnsiConsole.MarkupLine("[grey]Deja vacío el campo que no quieras usar[/]");

        var year = AnsiConsole.Prompt(new TextPrompt<string>("[cyan]Año:[/] [grey](Ej. 1921)[/]").AllowEmpty()
            .Validate(v => 
                string.IsNullOrWhiteSpace(v) || (int.TryParse(v, out var y) && y >= 1901)
                ? ValidationResult.Success()
                : ValidationResult.Error("Año incorrecto")
            )
        );

        query.Year = int.TryParse(year, out var parsedYear) ? parsedYear : null;
        query.Country = SolicitarFiltro("Pais de nacimiento", "Ej. Spain, France");
        query.Name = SolicitarFiltro("Nombre", "Ej. Einstein, Curie");
        query.Category = SolicitarFiltro("Categoría", "Chemistry | Economics | Literature | Medicine | Peace | Physics");
        query.Sex = SolicitarFiltro("Sexo", "Male | Female");

        query.Page = 1;
    }

    private static void MostrarFiltros(NobelQuery query)
    {
        var filters = new List<string>();
        
        if (query.Year.HasValue) filters.Add($"Año: {query.Year}");
        if (!string.IsNullOrWhiteSpace(query.Name)) filters.Add($"Nombre: {query.Name}");
        if (!string.IsNullOrWhiteSpace(query.Category)) filters.Add($"Categoria: {query.Category}");
        if (!string.IsNullOrWhiteSpace(query.Sex)) filters.Add($"Sexo: {query.Sex}");

        if (filters.Count == 0)
        {
            AnsiConsole.MarkupLine("[grey]Sin filtros activos[/]");
            return;
        }
        
        AnsiConsole.MarkupLine($"[grey]Filtros activos:[/] [cyan]{Markup.Escape(string.Join(" | ", filters))}[/]");
    }


    //Chat de IA
    private static async Task Chat()
    {
        AnsiConsole.Clear();

        AnsiConsole.Write(new FigletText("TableManager AI").Centered().Color(Color.Cyan));

        AnsiConsole.MarkupLine("[grey]Puedes realizar consultas sobre los Premios Nobel.[/]");
        AnsiConsole.MarkupLine("[grey]Escribe /salir para volver al menú principal.[/]\n");

        while (true)
        {
            var message = AnsiConsole.Prompt(new TextPrompt<string>("[bold cyan]Tú:[/]"));

            //Comprobar si el usuario quiere salir del chat
            if (message.Equals("/salir", StringComparison.OrdinalIgnoreCase))
            {
                AnsiConsole.MarkupLine("\n[yellow]Saliendo del chat...[/]");
                break;
            }

            if (string.IsNullOrWhiteSpace(message))
                continue;

            try
            {
                //Mostrar el mensaje del usuario
                AnsiConsole.MarkupLine($"\n[bold cyan]Tú:[/] {Markup.Escape(message)}");

                //Enviar mensaje a la API y esperar la respuesta
                var response = await AnsiConsole.Status().Spinner(Spinner.Known.Dots)
                    .StartAsync("El asistente está pensando...", async _ => await _chat.SendMessageAsync(message));

                //Mostrar respuesta del asistente
                AnsiConsole.Write(new Panel(Markup.Escape(response.Message)).Header("[bold green]TableManager AI[/]")
                        .BorderColor(Color.Green).Expand());

                AnsiConsole.WriteLine();
            }
            catch (HttpRequestException ex)
            {
                AnsiConsole.MarkupLine($"[bold red]Error de comunicación con la API:[/] " + $"{Markup.Escape(ex.Message)}");
            }
            catch (Exception ex)
            {
                AnsiConsole.MarkupLine($"[bold red]Error:[/] {Markup.Escape(ex.Message)}");
            }

            AnsiConsole.WriteLine();
        }

        // Eliminar el historial al abandonar el chat.
        try
        {
            await _chat.ClearHistoryAsync();
            AnsiConsole.MarkupLine("[green]Historial de conversación eliminado.[/]");
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[red]No se pudo eliminar el historial: " + $"{Markup.Escape(ex.Message)}[/]");
        }
    }


    // CSV

    private static async Task<string?> SeleccionarCsv()
    {
        if (OperatingSystem.IsMacOS())
        {
            var info = new ProcessStartInfo("osascript")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
            };
            
            info.ArgumentList.Add("-e");
            info.ArgumentList.Add("""
              POSIX path of (choose file with prompt "Seleccionar CSV")
              """);

            using var process = Process.Start(info)!;
            
            var path = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();
            return process.ExitCode == 0 ? path.Trim() : null;
        }

        return AnsiConsole.Ask<string>("[cyan]Ruta del fichero CSV:[/]").Trim().Trim('"');
    }

    private static async Task ImportarCsv()
    {
        var path = await SeleccionarCsv();
        if (path is null) return;

        if (!File.Exists(path))
        {
            AnsiConsole.MarkupLine("[red]El fichero no existe[/]");
            return;
        }
        
        var file = await File.ReadAllBytesAsync(path);
        var fileName = Path.GetFileName(path);

        using var validation = await _nobel.ValidateCsvAsync(file, fileName);

        if (!validation.IsSuccessStatusCode)
        {
            var error = await validation.Content.ReadAsStringAsync();
            AnsiConsole.MarkupLine($"[red]Error:[/] {Markup.Escape(error)}");
            return;
        }

        var result = await validation.Content.ReadFromJsonAsync<CsvResult>();
        AnsiConsole.MarkupLine($"[green]CSV válido: {result!.Count} registros[/]");

        var choice = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold]Tipo de importación[/]")
                .HighlightStyle(new Style(Color.Cyan))
                .AddChoices("Incremental", "Sustitutiva", "Cancelar")
        );

        if (choice == "Cancelar") return;

        var mode = choice == "Incremental" ? ImportMode.Incremental : ImportMode.Replace;

        if (mode == ImportMode.Replace)
            AnsiConsole.MarkupLine("[bold yellow]Se sustituirán todos los registros existentes[/]");

        if (!AnsiConsole.Confirm("¿Confirmar importación?", false)) return;
        
        var password = AnsiConsole.Prompt(new TextPrompt<string>("[cyan]Contraseña:[/]").Secret());
        using var response = await _nobel.ImportCsvAsync(file, fileName, mode, password);

        if (response.IsSuccessStatusCode)
        {
            var imported = await response.Content.ReadFromJsonAsync<CsvResult>();
            AnsiConsole.MarkupLine($"[green]Registros importados: {imported!.Count}[/]");
        }
        else if (response.StatusCode == HttpStatusCode.Forbidden)
        {
            AnsiConsole.MarkupLine("[red]Contraseña incorrecta o acceso denegado[/]");
        }
        else
        {
            var error = await response.Content.ReadAsStringAsync();
            AnsiConsole.MarkupLine($"[red]Error de importación: {response.StatusCode}[/]");
            AnsiConsole.MarkupLine($"[red]{Markup.Escape(error)}[/]");
        }
    }
    
    // USUARIOS

    private static async Task MenuUsuarios()
    {
        while (true)
        {
            AnsiConsole.Clear();
            AnsiConsole.MarkupLine("[bold cyan]Gestión de usuarios[/]");

            var opcion = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[bold]Opciones[/]")
                    .HighlightStyle(new Style(Color.Cyan))
                    .AddChoices(
                        "Listar usuarios",
                        "Crear usuario",
                        "Activar o desactivar usuario",
                        "Cambiar mi contraseña",
                        "Volver"
                    )
            );

            switch (opcion)
            {
                case "Listar usuarios":
                    await ListarUsuarios();
                    break;
                case "Crear usuario":
                    await CrearUsuario();
                    break;
                case "Activar o desactivar usuario":
                    await CambiarEstadoUsuario();
                    break;
                case "Cambiar mi contraseña":
                    await CambiarPassword();
                    break;
                case "Volver":
                    return;
            }
            
            AnsiConsole.MarkupLine("\n[grey]Pulsa una tecla para continuar...[/]");
            Console.ReadKey(true);
        }
    }

    private static async Task ListarUsuarios()
    {
        var userList = await _user.GetAllAsync();
        var table = new Table().Border(TableBorder.Rounded).AddColumn("ID").AddColumn("Usuario").AddColumn("Estado");

        foreach (var user in userList)
        {
            table.AddRow(
                user.Id.ToString(),
                Markup.Escape(user.UserName),
                user.IsActive ? "[green]Activo[/]" : "[red]Inactivo[/]"
            );
        }
        
        AnsiConsole.Write(table);
    }

    private static async Task CrearUsuario()
    {
        var username = AnsiConsole.Ask<string>("[cyan]Nombre del usuario:[/]");
        var password = AnsiConsole.Prompt(
            new TextPrompt<string>("[cyan]Contraseña:[/]")
                .Secret()
                .Validate(p => p.Length >= 12
                               && !string.IsNullOrWhiteSpace(p)
                                ? ValidationResult.Success()
                                : ValidationResult.Error("Mínimo 12 caracteres"))
        );

        if (!AnsiConsole.Confirm("¿Crear usuario?")) return;
        
        var currentPassword = AnsiConsole.Prompt(new TextPrompt<string>("[cyan]Contraseña actual:[/]").Secret());
        using var response = await _user.CreateAsync(username, password, currentPassword);
        await MostrarResultadoUsuario(response, "Usuario creado correctamente");
    }

    private static async Task CambiarEstadoUsuario()
    {
        await ListarUsuarios();
        
        var id = AnsiConsole.Ask<int>("[cyan]ID del usuario:[/]");
        var opcion = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title("[bold]Nuevo estado[/]")
                .AddChoices(
                    "Activar",
                    "Desactivar",
                    "Cancelar"
                )
        );

        if (opcion == "Cancelar") return;
        
        var isActive = opcion == "Activar";
        if (!AnsiConsole.Confirm($"¿{opcion} el usuario {id}?", false)) return;
        
        var password = AnsiConsole.Prompt(new TextPrompt<string>("[grey]Contraseña actual:[/]").Secret());
        using var response = await _user.ChangeStatusAsync(id, isActive, password);
        await MostrarResultadoUsuario(response, "Estado actualizado correctamente");
    }

    private static async Task CambiarPassword()
    {
        var currentPassword = AnsiConsole.Prompt(new TextPrompt<string>("[cyan]Contraseña actual:[/]").Secret());
        var newPassword = AnsiConsole.Prompt(
            new TextPrompt<string>("[cyan]Contraseña:[/]")
                .Secret()
                .Validate(p => p.Length >= 12
                               && !string.IsNullOrWhiteSpace(p)
                    ? ValidationResult.Success()
                    : ValidationResult.Error("Mínimo 12 caracteres"))
        );
        
        var confirmation = AnsiConsole.Prompt(new TextPrompt<string>("[cyan]Repite la contraseña de nuevo:[/]").Secret());
        if (newPassword != confirmation)
        {
            AnsiConsole.MarkupLine("[red]Las contraseñas no coinciden[/]");
            return;
        }

        using var response = await _user.ChangePasswordAsync(currentPassword, newPassword);
        await MostrarResultadoUsuario(response, "Estado actualizado correctamente");
    }

    private static async Task MostrarResultadoUsuario(HttpResponseMessage response, string successMessage)
    {
        if (response.IsSuccessStatusCode)
        {
            AnsiConsole.MarkupLine($"[green]{Markup.Escape(successMessage)}[/]");
            return;
        }
        
        if (response.StatusCode == HttpStatusCode.Forbidden)
        {
            AnsiConsole.MarkupLine($"[red]Contraseña incorrecta o acceso denegado[/]");
            return;
        }
        
        var error = await response.Content.ReadAsStringAsync();
        AnsiConsole.MarkupLine($"[red]Error: {response.StatusCode}[/]");
        AnsiConsole.MarkupLine(Markup.Escape(error));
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