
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
    private readonly LocalLlmService _localLlmService;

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
        ILoggerFactory loggerFactory,
        LocalLlmService localLlmService)
    {
        _configuration = configuration;
        _hostEnvironment = hostEnvironment;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _loggerFactory = loggerFactory;
        _localLlmService = localLlmService;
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

    //Extraer datos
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


    private async Task<string> ChatLocalAsync(
        string userMessage,
        string accessToken,
        CancellationToken cancellationToken)
    {
        var llmTools = BuildLlmTools();

        var prompt = $$"""
        Eres el asistente de TableManager. Responde siempre en español.

        Pregunta del usuario:
        {{userMessage}}

        Herramientas MCP disponibles:
        {{llmTools.ToJsonString()}}

        Si la pregunta requiere consultar datos de TableManager,
        debes elegir una herramienta MCP.

        Devuelve exclusivamente JSON válido.

        Para ejecutar una herramienta:
        {
          "type": "tool_call",
          "name": "nombre_herramienta",
          "arguments": {}
        }

        Si no necesitas consultar datos:
        {
          "type": "final",
          "content": "Respuesta en español"
        }

        No inventes nombres de herramientas ni argumentos.
        """;

        var modelResponse = await _localLlmService.GenerateAsync(
            prompt,
            cancellationToken);

        _logger.LogInformation(
            "Respuesta de selección del modelo local: {Response}",
            modelResponse);

        var start = modelResponse.IndexOf('{');
        var end = modelResponse.LastIndexOf('}');

        if (start < 0 || end <= start)
            throw new InvalidOperationException(
                $"Respuesta JSON no válida: {modelResponse}");

        using var document = JsonDocument.Parse(
            modelResponse.Substring(start, end - start + 1));

        var root = document.RootElement;
        var type = root.GetProperty("type").GetString();

        if (type == "final")
        {
            return root.GetProperty("content").GetString()
                ?? string.Empty;
        }

        if (type != "tool_call")
            throw new InvalidOperationException(
                $"Tipo de respuesta desconocido: {type}");

        var toolName = root.GetProperty("name").GetString()
            ?? throw new InvalidOperationException(
                "El modelo no ha indicado la herramienta.");

        var arguments = JsonSerializer.Deserialize<Dictionary<string, object?>>(
            root.GetProperty("arguments").GetRawText())
            ?? new Dictionary<string, object?>();

        _logger.LogInformation(
            "Ejecutando herramienta MCP local: {ToolName}",
            toolName);

        var result = await CallToolAsync(
            accessToken,
            toolName,
            arguments,
            cancellationToken);

        if (result.IsError == true)
            throw new InvalidOperationException(
                $"La herramienta MCP {toolName} ha devuelto un error.");

        var resultJson = JsonSerializer.Serialize(result);

        _logger.LogInformation(
            "Resultado MCP recibido. Preparando respuesta final.");

        var finalPrompt = $$"""
        Responde en español a la pregunta del usuario utilizando
        exclusivamente el resultado MCP que aparece a continuación.

        No solicites más herramientas.
        No inventes información.
        Si el resultado no contiene datos suficientes, indícalo.

        Pregunta:
        {{userMessage}}

        Resultado MCP:
        {{resultJson}}

        Redacta una respuesta clara y concisa.
        """;

        var finalResponse = await _localLlmService.GenerateAsync(
            finalPrompt,
            cancellationToken);

        _conversationHistory.Add(new JsonObject
        {
            ["role"] = "assistant",
            ["content"] = finalResponse
        });

        return finalResponse;
    }


    //EXTERNO IA

    public async Task<string> ChatAsync(
        string userMessage,
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userMessage);
        ArgumentException.ThrowIfNullOrWhiteSpace(accessToken);

        await _chatLock.WaitAsync(cancellationToken);

        var initialHistoryCount = _conversationHistory.Count;

        try
        {
            await EnsureConnectedAsync(accessToken, cancellationToken);

            _conversationHistory.Add(new JsonObject
            {
                ["role"] = "user",
                ["content"] = userMessage
            });

            var provider = _configuration["AI:Provider"]?
                .Trim()
                .ToLowerInvariant();

            // PROVEEDOR LOCAL
            if (provider == "local")
            {
                return await ChatLocalAsync(
                    userMessage,
                    accessToken,
                    cancellationToken);
            }

            // PROVEEDOR EXTERNO
            var endpoint = _configuration["AI:Endpoint"]
                ?? "https://api.openai.com/v1/chat/completions";

            var model = _configuration["AI:Model"]
                ?? "gpt-4.1-mini";

            var apiKey = _configuration["AI:ApiKey"];

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                throw new InvalidOperationException(
                    "No se ha configurado AI:ApiKey.");
            }

            using var http = _httpClientFactory.CreateClient();

            http.Timeout = TimeSpan.FromSeconds(90);

            http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", apiKey);

            var llmTools = BuildLlmTools();

            const int maxIterations = 5;

            for (int iteration = 0; iteration < maxIterations; iteration++)
            {
                cancellationToken.ThrowIfCancellationRequested();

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

                using var content = new StringContent(
                    requestBody.ToJsonString(),
                    Encoding.UTF8,
                    "application/json");

                using var response = await http.PostAsync(
                    endpoint,
                    content,
                    cancellationToken);

                var responseText = await response.Content.ReadAsStringAsync(
                    cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    throw new HttpRequestException(
                        $"Error del proveedor de IA: {response.StatusCode}. {responseText}",
                        null,
                        response.StatusCode);
                }

                using var document = JsonDocument.Parse(responseText);

                var message = document.RootElement
                    .GetProperty("choices")[0]
                    .GetProperty("message");

                if (message.TryGetProperty("tool_calls", out var toolCalls)
                    && toolCalls.ValueKind == JsonValueKind.Array
                    && toolCalls.GetArrayLength() > 0)
                {
                    _conversationHistory.Add(
                        JsonNode.Parse(message.GetRawText())!);

                    foreach (var toolCall in toolCalls.EnumerateArray())
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        var callId = toolCall.GetProperty("id").GetString()
                            ?? throw new InvalidOperationException(
                                "El modelo no ha proporcionado el ID de la llamada.");

                        var function = toolCall.GetProperty("function");

                        var toolName = function.GetProperty("name").GetString()
                            ?? throw new InvalidOperationException(
                                "El modelo no ha indicado la herramienta.");

                        var argumentsJson =
                            function.GetProperty("arguments").GetString() ?? "{}";

                        var arguments =
                            JsonSerializer.Deserialize<Dictionary<string, object?>>(
                                argumentsJson)
                            ?? new Dictionary<string, object?>();

                        _logger.LogInformation(
                            "Ejecutando herramienta MCP: {ToolName}",
                            toolName);

                        var result = await CallToolAsync(
                            accessToken,
                            toolName,
                            arguments,
                            cancellationToken);

                        _conversationHistory.Add(new JsonObject
                        {
                            ["role"] = "tool",
                            ["tool_call_id"] = callId,
                            ["content"] = ExtractToolContent(result)
                        });
                    }

                    continue;
                }

                if (message.TryGetProperty("content", out var finalContent)
                    && finalContent.ValueKind == JsonValueKind.String)
                {
                    var finalMessage = finalContent.GetString() ?? string.Empty;

                    _conversationHistory.Add(
                        JsonNode.Parse(message.GetRawText())!);

                    return finalMessage;
                }

                throw new InvalidOperationException(
                    "El modelo no ha devuelto una respuesta textual.");
            }

            throw new InvalidOperationException(
                "Se ha superado el máximo de iteraciones de herramientas.");
        }
        catch
        {
            _conversationHistory.RemoveRange(
                initialHistoryCount,
                _conversationHistory.Count - initialHistoryCount);

            throw;
        }
        finally
        {
            try
            {
                var client = _client;

                _client = null;
                _availableTools = null;

                if (client is not null)
                    await client.DisposeAsync();
            }
            catch (Exception)
            {
                _logger.LogWarning(
                    "No se pudo cerrar correctamente el proceso MCP.");
            }
            finally
            {
                _chatLock.Release();
            }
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
