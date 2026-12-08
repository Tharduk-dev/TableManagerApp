
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TableManager.Api.Services;

public sealed class MCPClientService : IAsyncDisposable
{
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _hostEnvironment;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<MCPClientService> _logger;
    private readonly ILoggerFactory _loggerFactory;

    //Viene a ser como Lock pero en este caso solo en este servicio
    private readonly SemaphoreSlim _connectionLock = new(1, 1);

    private McpClient? _client;
    private IList<McpClientTool>? _availableTools;

    private bool _disposed;

    //Semaforo para el chat
    private readonly SemaphoreSlim _chatLock = new(1, 1);

    //Historial único de la conversación
    //Se conserva mientras la API esté en ejecución
    private readonly List<JsonNode> _conversationHistory =
    [
        new JsonObject
        {
            ["role"] = "system",
            ["content"] = """
                Eres un asistente especializado en TableManager
                y en la gestión de los Premios Nobel.

                Responde siempre en español.

                Utiliza las herramientas MCP disponibles cuando
                necesites consultar o gestionar información.

                No inventes datos ni resultados.

                Para responder sobre los datos almacenados,
                utiliza exclusivamente la información obtenida
                del repositorio mediante las herramientas MCP.

                No afirmes que has realizado una operación
                si la herramienta no ha confirmado su éxito.

                Si no necesitas ninguna herramienta,
                responde directamente al usuario.

                Ofrece respuestas claras y concisas.
                """
        }
    ];

    public MCPClientService(
        IConfiguration configuration,
        IHostEnvironment hostEnvironment,
        IHttpClientFactory httpClientFactory,
        ILogger<MCPClientService> logger,
        ILoggerFactory loggerFactory)
    {
        _configuration = configuration;
        _hostEnvironment = hostEnvironment;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _loggerFactory = loggerFactory;
    }

    //CONEXIÓN CON MCP SERVER

    private async Task EnsureConnectedAsync(string accessToken, CancellationToken cancellationToken)
    {
        await GetClientAsync(accessToken, cancellationToken);
    }

    private async Task<McpClient> GetClientAsync(string accessToken, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        // La API es la única propietaria del DataSet y de los DAO.
        var baseUrl = _configuration["McpServer:ApiBaseUrl"];
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var apiUri)
            || (apiUri.Scheme != Uri.UriSchemeHttp && apiUri.Scheme != Uri.UriSchemeHttps)
            || !apiUri.IsLoopback || apiUri.AbsolutePath != "/"
            || apiUri.UserInfo.Length != 0 || apiUri.Query.Length != 0 || apiUri.Fragment.Length != 0)
            throw new InvalidOperationException("Configura McpServer:ApiBaseUrl con la URL local de la API.");

        // La conexión solo se reutiliza dentro de la petición de chat actual.
        if (_client is not null && !_client.Completion.IsCompleted)
            return _client;

        await _connectionLock.WaitAsync(cancellationToken);

        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_client is not null && !_client.Completion.IsCompleted)
                return _client;

            //Cerrar la sesión anterior si ha terminado
            if (_client is not null)
            {
                _logger.LogInformation("Cerrando la sesión MCP anterior.");

                await _client.DisposeAsync();

                _client = null;
                _availableTools = null;
            }

            var serverPath = ResolveServerAssemblyPath();

            //Variables de entorno que necesita el proceso MCP
            var environmentVariables = StdioClientTransportOptions.GetDefaultEnvironmentVariables();

            // No pasar la cadena de conexión ni el JWT como argumentos visibles al LLM.
            environmentVariables["Api__BaseUrl"] = apiUri.AbsoluteUri;
            environmentVariables["Api__AccessToken"] = accessToken;

            var dotnetRoot = Environment.GetEnvironmentVariable("DOTNET_ROOT");

            if (!string.IsNullOrWhiteSpace(dotnetRoot))
                environmentVariables["DOTNET_ROOT"] = dotnetRoot;

            //Transporte de comunicación mediante STDIO
            var transport = new StdioClientTransport(
                new StdioClientTransportOptions
                {
                    Name = "TableManager.MCPServer",
                    Command = _configuration["McpServer:Command"] ?? "dotnet",
                    Arguments = [serverPath],
                    WorkingDirectory = Path.GetDirectoryName(serverPath),

                    EnvironmentVariables = environmentVariables,
                    InheritEnvironmentVariables = false,

                    ShutdownTimeout = TimeSpan.FromSeconds(_configuration.GetValue<int?>("McpServer:ShutdownTimeoutSeconds") ?? 10)
                },
                _loggerFactory);

            _logger.LogInformation("Iniciando MCPServer desde {ServerPath}", serverPath);

            var client = await McpClient.CreateAsync(
                transport,
                cancellationToken: cancellationToken);

            try
            {
                //Descubrir las herramientas disponibles
                var tools = await client.ListToolsAsync(cancellationToken: cancellationToken);

                _client = client;
                _availableTools = tools;

                _logger.LogInformation(
                    "Conexión MCP establecida. Herramientas disponibles: {Count}",
                    tools.Count);

                return client;
            }
            catch
            {
                await client.DisposeAsync();
                throw;
            }
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    //LOCALIZAR MCP SERVER

    private string ResolveServerAssemblyPath()
    {
        var configuredPath = _configuration["McpServer:AssemblyPath"];

        var path = string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine(AppContext.BaseDirectory, "mcpserver", "TableManager.MCPServer.dll")
            : Path.IsPathRooted(configuredPath)
                ? configuredPath
                : Path.Combine(_hostEnvironment.ContentRootPath, configuredPath);

        path = Path.GetFullPath(path);

        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                "No se encuentra TableManager.MCPServer.dll. " +
                "Comprueba que el servidor MCP se ha compilado y " +
                "copiado a la carpeta mcpserver de la API. " +
                "También puedes configurar McpServer:AssemblyPath.",
                path);
        }

        return path;
    }

    //EJECUTAR HERRAMIENTA MCP

    private async Task<CallToolResult> CallToolAsync(string accessToken, string toolName, IReadOnlyDictionary<string, object?>? arguments = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolName);

        var client = await GetClientAsync(accessToken, cancellationToken);

        if (!_availableTools!.Any(t => t.Name == toolName))
        {
            throw new ArgumentException(
                $"La herramienta MCP '{toolName}' no está disponible.");
        }

        var result = await client.CallToolAsync(toolName, arguments ?? new Dictionary<string, object?>(),
            cancellationToken: cancellationToken);

        if (result.IsError == true)
        {
            _logger.LogWarning("La herramienta MCP {ToolName} ha devuelto un error.", toolName);
        }

        return result;
    }

    //Palabras clave para el chat
    private async Task<string?> TryHandleQuickCommandAsync(string userMessage, string accessToken, CancellationToken cancellationToken)
    {
        var input = userMessage.Trim();

        // Separar la palabra clave del argumento.
        var separator = input.IndexOfAny(new[] { ' ', '\t', ':' });

        var command = separator >= 0 ? input[..separator].ToLowerInvariant()
            : input.ToLowerInvariant();

        var argument = separator >= 0 ? input[(separator + 1)..].Trim()
            : string.Empty;

        switch (command)
        {
            case "año":
            case "ano":
                {
                    if (!int.TryParse(argument, out var year) || year < 1901)
                        return "Formato incorrecto. Escribe: año 2011";

                    var items = await SearchAllNobelItemsAsync(accessToken,
                        new Dictionary<string, object?>
                        {
                            ["year"] = year
                        },
                        cancellationToken);

                    if (items.Count == 0)
                        return $"No se encontraron premios Nobel para el año {year}.";

                    var rows = items.Select(item => new[]
                    {
                        ReadJsonString(item, "category"),
                        ReadJsonString(item, "fullName"),
                        ReadJsonString(item, "birthCountry")
                    }).ToList();

                    return $"PREMIOS NOBEL DEL AÑO {year} ({items.Count} laureados)\n\n" +
                        FormatAsciiTable(
                            new[] { "CATEGORÍA", "LAUREADO", "PAÍS" },
                            rows);
                }

            case "laureado":
                {
                    if (string.IsNullOrWhiteSpace(argument))
                        return "Indica el nombre. Ejemplo: laureado Marie Curie";

                    var items = await SearchAllNobelItemsAsync(accessToken,
                        new Dictionary<string, object?>
                        {
                            ["name"] = argument
                        },
                        cancellationToken);

                    if (items.Count == 0)
                        return $"No se encontraron laureados con el nombre '{argument}'.";

                    var rows = items.Select(item => new[]
                    {
                        ReadJsonString(item, "year"),
                        ReadJsonString(item, "category"),
                        ReadJsonString(item, "fullName"),
                        ReadJsonString(item, "birthCountry")
                    }).ToList();

                    return $"RESULTADOS PARA '{argument}' ({items.Count} registros)\n\n" +
                        FormatAsciiTable(new[] { "AÑO", "CATEGORÍA", "LAUREADO", "PAÍS" },rows);
                }

            default:
                return null;
        }
    }

    private async Task<List<JsonElement>> SearchAllNobelItemsAsync(string accessToken,Dictionary<string, object?> filters, CancellationToken cancellationToken)
    {
        const int pageSize = 100;

        var allItems = new List<JsonElement>();

        var totalPages = 1;

        for (var page = 1; page <= totalPages; page++)
        {
            var arguments = new Dictionary<string, object?>(filters)
            {
                ["page"] = page,
                ["pageSize"] = pageSize
            };

            IReadOnlyDictionary<string, object?> toolArguments = arguments;

            var result = await CallToolAsync(accessToken: accessToken, toolName: "search_nobel_laureates",
                arguments: arguments, cancellationToken: cancellationToken);

            if (result.IsError == true)
                throw new InvalidOperationException(
                    "No se pudo realizar la búsqueda de premios Nobel.");

            var toolContent = ExtractToolContent(result);

            using var document = JsonDocument.Parse(toolContent);

            var root = document.RootElement;

            if (!root.TryGetProperty("items", out var items)
                || items.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidOperationException(
                    "La herramienta MCP no ha devuelto una lista de resultados válida.");
            }

            foreach (var item in items.EnumerateArray())
            {
                allItems.Add(item.Clone());
            }

            if (root.TryGetProperty("totalPages", out var pages)
                && pages.TryGetInt32(out var pageCount))
            {
                totalPages = Math.Max(1, pageCount);
            }
        }

        return allItems;
    }

    //Extraer resultados
    private static string ExtractToolContent(CallToolResult result)
    {
        var serializedResult = JsonSerializer.Serialize(result);

        using var document = JsonDocument.Parse(serializedResult);

        if (!document.RootElement.TryGetProperty("content", out var content)
            || content.ValueKind != JsonValueKind.Array)
        {
            return serializedResult;
        }

        var texts = new List<string>();

        foreach (var block in content.EnumerateArray())
        {
            if (block.TryGetProperty("text", out var text)
                && text.ValueKind == JsonValueKind.String)
            {
                var value = text.GetString();

                if (!string.IsNullOrWhiteSpace(value))
                    texts.Add(value);
            }
        }

        return texts.Count > 0
            ? string.Join(Environment.NewLine, texts)
            : serializedResult;
    }

    //CONVERTIR HERRAMIENTAS MCP A FORMATO OPENAI

    private JsonArray BuildLlmTools()
    {
        var tools = new JsonArray();

        foreach (var tool in _availableTools!)
        {
            tools.Add(new JsonObject
            {
                ["type"] = "function",
                ["function"] = new JsonObject
                {
                    ["name"] = tool.Name,
                    ["description"] = tool.Description,
                    ["parameters"] = JsonNode.Parse(tool.JsonSchema.GetRawText())
                }
            });
        }

        return tools;
    }

    //COMUNICACIÓN CON EL MODELO DE IA


    public async Task<string> ChatAsync(string userMessage, string accessToken, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userMessage);
        ArgumentException.ThrowIfNullOrWhiteSpace(accessToken);

        //Evitar que dos mensajes modifiquen simultáneamente el historial
        await _chatLock.WaitAsync(cancellationToken);

        //Guardar el tamaño inicial por si falla la petición
        var initialHistoryCount = _conversationHistory.Count;

        try
        {
            //Asegurarnos de que MCP está conectado
            await EnsureConnectedAsync(accessToken, cancellationToken);

            // Comprobar si el usuario ha introducido un comando rápido
            var quickResponse = await TryHandleQuickCommandAsync(
                userMessage, accessToken, cancellationToken);

            if (quickResponse is not null)
            {
                return quickResponse;
            }

            var endpoint = _configuration["AI:Endpoint"] ?? "https://api.openai.com/v1/chat/completions";

            var model = _configuration["AI:Model"] ?? "gpt-4.1-mini";

            var apiKey = _configuration["AI:ApiKey"] ?? "empty";

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                throw new InvalidOperationException("No se ha configurado AI:ApiKey.");
            }

            using var http = _httpClientFactory.CreateClient();

            http.Timeout = TimeSpan.FromSeconds(90);

            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            //Añadir el mensaje del usuario al historial
            _conversationHistory.Add(new JsonObject
            {
                ["role"] = "user",
                ["content"] = userMessage
            });

            //Obtener las herramientas disponibles en MCP
            var llmTools = BuildLlmTools();

            const int maxIterations = 7;

            for (int iteration = 0; iteration < maxIterations; iteration++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                //Preparar la petición al modelo
                var requestBody = new JsonObject
                {
                    ["model"] = model,
                    ["temperature"] = 0,
                    ["messages"] = new JsonArray(
                        _conversationHistory
                            .Select(m => m.DeepClone())
                            .ToArray()),

                    ["tools"] = llmTools.DeepClone(),
                    ["tool_choice"] = "auto"
                };

                using var content = new StringContent(requestBody.ToJsonString(), Encoding.UTF8, "application/json");

                //Enviar petición al modelo
                using var response = await http.PostAsync(endpoint, content, cancellationToken);

                var responseText = await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    throw new HttpRequestException($"Error del proveedor de IA: {response.StatusCode}. " +
                        $"{responseText}",
                        null,
                        response.StatusCode);
                }

                using var document = JsonDocument.Parse(responseText);

                var message = document.RootElement.GetProperty("choices")[0].GetProperty("message");

                //Comprobar si el modelo necesita utilizar herramientas
                if (message.TryGetProperty("tool_calls", out var toolCalls) && toolCalls.ValueKind == JsonValueKind.Array
                    && toolCalls.GetArrayLength() > 0)
                {
                    //Guardar la respuesta del modelo con sus tool_calls
                    _conversationHistory.Add(JsonNode.Parse(message.GetRawText())!);

                    //Ejecutar las herramientas solicitadas
                    foreach (var toolCall in toolCalls.EnumerateArray())
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        var callId = toolCall.GetProperty("id").GetString()
                            ?? throw new InvalidOperationException("El modelo no ha proporcionado el ID de la llamada.");

                        var function = toolCall.GetProperty("function");

                        var toolName = function.GetProperty("name").GetString()
                            ?? throw new InvalidOperationException("El modelo no ha indicado la herramienta.");

                        var argumentsJson = function.GetProperty("arguments").GetString() ?? "{}";

                        var arguments = JsonSerializer.Deserialize<Dictionary<string, object?>>(argumentsJson)
                            ?? new Dictionary<string, object?>();

                        _logger.LogInformation("Ejecutando herramienta MCP: {ToolName}", toolName);

                        //Ejecutar herramienta mediante MCPClient
                        var result = await CallToolAsync(accessToken, toolName, arguments, cancellationToken);

                        //Añadir el resultado al historial
                        _conversationHistory.Add(new JsonObject
                        {
                            ["role"] = "tool",
                            ["tool_call_id"] = callId,
                            ["content"] = ExtractToolContent(result)
                        });
                    }

                    //Volver a consultar al modelo con los resultados
                    continue;
                }

                //Si no necesita herramientas, tenemos la respuesta final
                if (message.TryGetProperty("content", out var finalContent)
                    && finalContent.ValueKind == JsonValueKind.String)
                {
                    var finalMessage = finalContent.GetString() ?? string.Empty;

                    //Guardar también la respuesta del asistente
                    _conversationHistory.Add(JsonNode.Parse(message.GetRawText())!);

                    return finalMessage;
                }

                throw new InvalidOperationException("El modelo no ha devuelto una respuesta textual.");
            }

            throw new InvalidOperationException("Se ha superado el máximo de iteraciones de herramientas.");
        }
        catch
        {
            //Si falla una petición, eliminar sus mensajes incompletos
            _conversationHistory.RemoveRange(initialHistoryCount, _conversationHistory.Count - initialHistoryCount);

            throw;
        }
        finally
        {
            // El proceso hijo conserva el JWT solo durante esta petición.
            // Cerrarlo antes de permitir que otra petición utilice el servicio.
            try
            {
                var client = _client;
                _client = null;
                _availableTools = null;
                if (client is not null) await client.DisposeAsync();
            }
            catch (Exception)
            {
                _logger.LogWarning("No se pudo cerrar correctamente el proceso MCP.");
            }
            finally
            {
                _chatLock.Release();
            }
        }
    }

    private static string ReadJsonString(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value)
            || value.ValueKind == JsonValueKind.Null)
        {
            return "-";
        }

        var text = value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : value.ToString();

        return string.IsNullOrWhiteSpace(text) ? "-" : text;
    }


    private static string FormatAsciiTable(string[] headers, List<string[]> rows)
    {
        var widths = headers.Select((header, index) =>
            Math.Max(
                header.Length,
                rows.Max(row => row[index].Length)
            )).ToArray();

        var border = "+" +
            string.Join("+", widths.Select(width =>
                new string('-', width + 2))) +
            "+";

        var builder = new StringBuilder();

        void AppendRow(IReadOnlyList<string> cells)
        {
            builder.Append("|");

            for (var i = 0; i < cells.Count; i++)
            {
                builder.Append(" ")
                    .Append(cells[i].PadRight(widths[i]))
                    .Append(" |");
            }

            builder.AppendLine();
        }

        builder.AppendLine(border);

        AppendRow(headers);

        builder.AppendLine(border);

        foreach (var row in rows)
        {
            AppendRow(row);
        }

        builder.AppendLine(border);

        return builder.ToString();
    }


    //LIBERAR RECURSOS

    //limpiar conversación
    public async Task ClearConversationHistoryAsync(CancellationToken cancellationToken = default)
    {
        await _chatLock.WaitAsync(cancellationToken);

        try
        {
            //Mantener el mensaje system y eliminar el resto
            if (_conversationHistory.Count > 1)
            {
                _conversationHistory.RemoveRange(1, _conversationHistory.Count - 1);
            }

            _logger.LogInformation("Historial de conversación eliminado.");
        }
        finally
        {
            _chatLock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _chatLock.WaitAsync();

        try
        {
            await _connectionLock.WaitAsync();

            try
            {
                if (_disposed) return;

                _disposed = true;

                if (_client is not null)
                {
                    await _client.DisposeAsync();
                    _client = null;
                    _availableTools = null;
                }
            }
            finally
            {
                _connectionLock.Release();
            }
        }
        finally
        {
            _chatLock.Release();
        }
    }

}
