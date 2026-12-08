
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using TableManager.Contracts.Enums;
using TableManager.Repositorio.Services;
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
    private readonly PersistenceService _persistenceService;

    //Viene a ser como Lock pero en este caso solo en este servicio
    private readonly SemaphoreSlim _connectionLock = new(1, 1);

    private McpClient? _client;
    private IList<McpClientTool>? _availableTools;

    private string? _connectedConnectionString;
    private PersistenceMode? _connectedPersistenceMode;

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
        ILoggerFactory loggerFactory,
        PersistenceService persistenceService)
    {
        _configuration = configuration;
        _hostEnvironment = hostEnvironment;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _loggerFactory = loggerFactory;
        _persistenceService = persistenceService;
    }

    //CONEXIÓN CON MCP SERVER

    private async Task EnsureConnectedAsync(CancellationToken cancellationToken)
    {
        await GetClientAsync(cancellationToken);
    }

    private async Task<McpClient> GetClientAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var connectionString = _configuration.GetConnectionString("MariaDB");
        var persistenceMode = _persistenceService.ActiveMode;

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("No está configurada ConnectionStrings:MariaDB.");
        }

        //Reutilizar la sesión si sigue activa y la configuración no ha cambiado
        if (_client is not null
            && !_client.Completion.IsCompleted
            && _connectedConnectionString == connectionString
            && _connectedPersistenceMode == persistenceMode)
        {
            return _client;
        }

        await _connectionLock.WaitAsync(cancellationToken);

        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            //Volver a comprobar después de adquirir el bloqueo
            connectionString = _configuration.GetConnectionString("MariaDB");
            persistenceMode = _persistenceService.ActiveMode;

            if (_client is not null
                && !_client.Completion.IsCompleted
                && _connectedConnectionString == connectionString
                && _connectedPersistenceMode == persistenceMode)
            {
                return _client;
            }

            //Cerrar la sesión anterior si ha terminado o cambiado la configuración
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

            environmentVariables["ConnectionStrings__MariaDB"] = connectionString!;
            environmentVariables["Persistence__Mode"] = persistenceMode.ToString();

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

                _connectedConnectionString = connectionString;
                _connectedPersistenceMode = persistenceMode;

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

    //OBTENER HERRAMIENTAS MCP

    public async Task<IList<McpClientTool>> GetToolsAsync(CancellationToken cancellationToken = default)
    {
        await EnsureConnectedAsync(cancellationToken);

        return _availableTools!;
    }

    //EJECUTAR HERRAMIENTA MCP

    public async Task<CallToolResult> CallToolAsync(string toolName,IReadOnlyDictionary<string, object?>? arguments = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolName);

        var client = await GetClientAsync(cancellationToken);

        if (!_availableTools!.Any(t => t.Name == toolName))
        {
            throw new ArgumentException(
                $"La herramienta MCP '{toolName}' no está disponible.");
        }

        var result = await client.CallToolAsync(toolName,arguments ?? new Dictionary<string, object?>(),
            cancellationToken: cancellationToken);

        if (result.IsError == true)
        {
            _logger.LogWarning("La herramienta MCP {ToolName} ha devuelto un error.",toolName);
        }

        return result;
    }

    //Extraer contenido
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


    public async Task<string> ChatAsync(string userMessage, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userMessage);

        //Evitar que dos mensajes modifiquen simultáneamente el historial
        await _chatLock.WaitAsync(cancellationToken);

        //Guardar el tamaño inicial por si falla la petición
        var initialHistoryCount = _conversationHistory.Count;

        try
        {
            //Asegurarnos de que MCP está conectado
            await EnsureConnectedAsync(cancellationToken);

            var endpoint = _configuration["AI:Endpoint"] ?? "http://192.168.100.209:11434/v1/chat/completions";

            var model = _configuration["AI:Model"] ?? "qwen3.5:9b";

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

            const int maxIterations = 10;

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

                        var arguments =JsonSerializer.Deserialize<Dictionary<string, object?>>(argumentsJson)
                            ?? new Dictionary<string, object?>();

                        _logger.LogInformation("Ejecutando herramienta MCP: {ToolName}", toolName);

                        //Ejecutar herramienta mediante MCPClient
                        var result = await CallToolAsync(toolName, arguments, cancellationToken);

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
            _chatLock.Release();
        }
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
