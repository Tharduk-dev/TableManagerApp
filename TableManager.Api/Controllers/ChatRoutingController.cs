using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using TableManager.Api.Options;
using TableManager.Api.Services;
using TableManager.Contracts.DTOs;
using TableManager.Contracts.Routing;

namespace TableManager.Api.Controllers;

[ApiController]
[Authorize]
[Route(Endpoints.Chat.BasePath)]
public class ChatRoutingController(IWebHostEnvironment environment, IConfiguration configuration,
    IOptionsMonitor<ChatRoutingOptions> options,AuthService authService, ILogger<ChatRoutingController> logger) 
    : ControllerBase
{
    // Serializar las escrituras del fichero del enrutador.
    private static readonly SemaphoreSlim WriteLock = new(1, 1);

    [HttpGet(Endpoints.Chat.Routing)]
    public IActionResult GetMode() => Ok(options.CurrentValue.Mode.ToString());

    [HttpPut(Endpoints.Chat.Routing)]
    public async Task<IActionResult> ChangeMode([FromBody] ChangeChatRoutingRequest request, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentId))
            return Unauthorized();
        if (!await authService.ValidateCredentialsAsync(currentId, request.Password))
            return Forbid();
        if (request.Mode is null || !Enum.IsDefined(request.Mode.Value))
            return BadRequest("Modo de enrutamiento no válido");

        await WriteLock.WaitAsync(cancellationToken);
        try
        {
            var path = Path.Combine(environment.ContentRootPath, ChatRoutingOptions.FileName);
            var temporaryPath = path + ".tmp";
            var json = JsonSerializer.Serialize(new
            {
                ChatRouting = new { Mode = request.Mode.Value.ToString() }
            }, new JsonSerializerOptions { WriteIndented = true });

            // Publicar el JSON completo antes de recargar las opciones.
            await System.IO.File.WriteAllTextAsync(temporaryPath, json, cancellationToken);
            System.IO.File.Move(temporaryPath, path, overwrite: true);
            ((IConfigurationRoot)configuration).Reload();

            return Ok(options.CurrentValue.Mode.ToString());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "No se pudo guardar la configuración del enrutador");
            return Problem("No se pudo guardar la configuración del enrutador.");
        }
        finally
        {
            WriteLock.Release();
        }
    }
}
