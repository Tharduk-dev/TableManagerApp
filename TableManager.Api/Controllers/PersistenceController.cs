using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using TableManager.Api.Services;
using TableManager.Contracts.DTOs;
using TableManager.Contracts.Routing;
using TableManager.Repositorio.Options;
using TableManager.Repositorio.Services;

namespace TableManager.Api.Controllers;

[ApiController]
[Authorize]
[Route(Endpoints.Persistence.BasePath)]
public class PersistenceController(
    IWebHostEnvironment environment,
    AuthService authService,
    PersistenceService persistenceService,
    ILogger<PersistenceController> logger
) : ControllerBase
{
    [HttpGet(Endpoints.Persistence.GetMode)]
    public IActionResult GetMode()
    {
        return Ok(persistenceService.ActiveMode.ToString());
    }

    [HttpPut(Endpoints.Persistence.ChangeMode)]
    public async Task<IActionResult> ChangeMode([FromBody] ChangePersistenceRequest request)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentId)) 
            return Unauthorized();
        
        if (!await authService.ValidateCredentialsAsync(currentId, request.Password))
            return Forbid();

        if (request.Mode is null || !Enum.IsDefined(request.Mode.Value))
            return BadRequest("Modo de persistencia no válido");
        
        var mode = request.Mode.Value;
        var settingsFile = $"appsettings.{environment.EnvironmentName}.json";
        var path = Path.Combine(environment.ContentRootPath,settingsFile);

        if (!System.IO.File.Exists(path))
            path = Path.Combine(environment.ContentRootPath, "appsettings.json");
        
        var json = JsonNode.Parse(await System.IO.File.ReadAllTextAsync(path))!.AsObject();
        if (json[PersistenceOptions.SectionName] is null)
            json[PersistenceOptions.SectionName] = new JsonObject();
        json[PersistenceOptions.SectionName]!["Mode"] = mode.ToString();

        var jsonString = json.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        
        persistenceService.ChangeMode(mode);

        try
        {
            await System.IO.File.WriteAllTextAsync(path, jsonString);
        }
        catch (Exception e) when ( e is IOException or UnauthorizedAccessException)
        {
            logger.LogError(e, "Error guardando el modo de persistencia");
            return Problem(
                detail:
                $"El modo ha cambiado pero no se ha guardado la configuración. Modo Activo: {persistenceService.ActiveMode}");
        }
        
        return Ok(persistenceService.ActiveMode.ToString());
    }

    [HttpGet(Endpoints.Persistence.HasChanges)]
    public IActionResult HasChanges()
    {
        return Ok(persistenceService.HasChanges());
    }

    [HttpPost(Endpoints.Persistence.Save)]
    public IActionResult SaveChanges()
    {
        persistenceService.SaveChanges();
        return NoContent();
    }

    [HttpPost(Endpoints.Persistence.Undo)]
    public IActionResult UndoLastChange()
    {
        return persistenceService.UndoLastChange() ? NoContent() : Conflict("No se puede desahacer la operación");
    }
}