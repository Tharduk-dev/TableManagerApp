
using LLama;
using LLama.Common;
using LLama.Sampling;
using System.Text;

namespace TableManager.Api.Services;

/// <summary>
/// Gestiona la carga del modelo GGUF y la generación de respuestas
/// mediante LLamaSharp.
/// </summary>
public sealed class LocalLlmService : IAsyncDisposable
{
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _hostEnvironment;
    private readonly ILogger<LocalLlmService> _logger;

    // Protege el modelo frente a inferencias simultáneas.
    private readonly SemaphoreSlim _inferenceLock = new(1, 1);

    // Pesos del modelo y parámetros reutilizables.
    private LLamaWeights? _model;
    private ModelParams? _modelParams;

    private bool _disposed;

    public LocalLlmService(
        IConfiguration configuration,
        IHostEnvironment hostEnvironment,
        ILogger<LocalLlmService> logger)
    {
        _configuration = configuration;
        _hostEnvironment = hostEnvironment;
        _logger = logger;
    }

    /// <summary>
    /// Carga el modelo GGUF una única vez.
    /// </summary>
    private void EnsureModelLoaded()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_model is not null)
            return;

        var configuredPath =
            _configuration["AI:Local:ModelPath"];

        if (string.IsNullOrWhiteSpace(configuredPath))
        {
            throw new InvalidOperationException(
                "No se ha configurado AI:Local:ModelPath.");
        }

        var modelPath = Path.IsPathRooted(configuredPath)
            ? configuredPath
            : Path.Combine(
                _hostEnvironment.ContentRootPath,
                configuredPath);

        modelPath = Path.GetFullPath(modelPath);

        if (!File.Exists(modelPath))
        {
            throw new FileNotFoundException(
                "No se encuentra el modelo GGUF configurado.",
                modelPath);
        }

        var contextSize =
            _configuration.GetValue<uint?>(
                "AI:Local:ContextSize") ?? 4096;

        var gpuLayerCount =
            _configuration.GetValue<int?>(
                "AI:Local:GpuLayerCount") ?? 0;

        if (contextSize == 0)
        {
            throw new InvalidOperationException(
                "AI:Local:ContextSize debe ser mayor que cero.");
        }

        if (gpuLayerCount < 0)
        {
            throw new InvalidOperationException(
                "AI:Local:GpuLayerCount no puede ser negativo.");
        }

        _logger.LogInformation(
            "Cargando modelo GGUF desde {ModelPath}",
            modelPath);

        var parameters = new ModelParams(modelPath)
        {
            ContextSize = contextSize,
            GpuLayerCount = gpuLayerCount
        };

        // Cargar los pesos del modelo en memoria.
        var model = LLamaWeights.LoadFromFile(parameters);

        // Conservar los recursos para futuras inferencias.
        _modelParams = parameters;
        _model = model;

        _logger.LogInformation(
            "Modelo local cargado correctamente.");
    }

    /// <summary>
    /// Genera una respuesta independiente de las anteriores.
    /// </summary>
    public async Task<string> GenerateAsync(
        string prompt,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prompt);

        await _inferenceLock.WaitAsync(cancellationToken);

        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            // Cargar el modelo solamente en la primera petición.
            EnsureModelLoaded();

            var inferenceParams = new InferenceParams
            {
                MaxTokens = 256,

                SamplingPipeline = new DefaultSamplingPipeline
                {
                    Temperature = 0.2f
                }
            };

            // Crear un executor sin estado conversacional.
            var executor = new StatelessExecutor(
                _model!,
                _modelParams!)
            {
                // Utilizar la plantilla del modelo GGUF.
                ApplyTemplate = true,

                // Instrucciones generales del asistente.
                SystemMessage = """
                    Eres un asistente especializado en TableManager
                    y en la gestión de los Premios Nobel.

                    Responde siempre en español.

                    No inventes datos ni resultados.

                    Ofrece respuestas claras y concisas.
                    """
            };

            var response = new StringBuilder();

            await foreach (var token in executor.InferAsync(
                prompt,
                inferenceParams,
                cancellationToken))
            {
                response.Append(token);
            }

            return response.ToString().Trim();
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation(
                "Inferencia local cancelada.");

            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error durante la inferencia del modelo local.");

            throw;
        }
        finally
        {
            _inferenceLock.Release();
        }
    }

    /// <summary>
    /// Libera los recursos del modelo al cerrar la API.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        await _inferenceLock.WaitAsync();

        try
        {
            if (_disposed)
                return;

            _disposed = true;

            _model?.Dispose();
            _model = null;
            _modelParams = null;

            _logger.LogInformation(
                "Recursos del modelo local liberados.");
        }
        finally
        {
            _inferenceLock.Release();
        }
    }
}
