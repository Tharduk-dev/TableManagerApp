using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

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
    IOptionsMonitor<PersistenceOptions> options,
    IWebHostEnvironment environment,
    AuthService authService,
    PersistenceService persistenceService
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
        if (!authService.ValidateCredentials(User.Identity?.Name,request.Password))
            return Forbid();

        if (request.Mode is null || !Enum.IsDefined(request.Mode.Value))
            return BadRequest("Modo de persistencia no válido");

        var settingsFile = $"appsettings.{environment.EnvironmentName}.json";
        var path = Path.Combine(environment.ContentRootPath,settingsFile);

        if (!System.IO.File.Exists(path))
            path = Path.Combine(environment.ContentRootPath, "appsettings.json");
        
        var json = JsonNode.Parse(await System.IO.File.ReadAllTextAsync(path))!;
        json[PersistenceOptions.SectionName]!["Mode"] = request.Mode.Value.ToString();

        var jsonString = json.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        await System.IO.File.WriteAllTextAsync(path, jsonString);

        return Ok(request.Mode.Value.ToString());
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