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

/// <summary>
/// Controlador de persistencia
/// Expone los endpoints para consultar y modificar el modo de persistencia,
/// guardar los cambios pendientes y deshacer operaciones en modo desconectado
/// </summary>
/// <param name="environment">Información del entorno de ejecución.</param>
/// <param name="authService">Servicio de validación de credenciales.</param>
/// <param name="persistenceService">Servicio de gestión de la persistencia.</param>
/// <param name="logger">Registro de eventos y errores del controlador.</param>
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
    // Consultar al servicio de persistencia y devolver el modo activo
    [HttpGet(Endpoints.Persistence.GetMode)]
    public IActionResult GetMode()
    {
        return Ok(persistenceService.ActiveMode.ToString());
    }

    // Petición de actualización del modo de persistencia
    [HttpPut(Endpoints.Persistence.ChangeMode)]
    public async Task<IActionResult> ChangeMode([FromBody] ChangePersistenceRequest request)
    {
        // Recuperar el ID del usuario autenticado desde el JWT
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentId)) 
            return Unauthorized();
        
        // Confirmar las credenciales antes de cambiar la persistencia.
        if (!await authService.ValidateCredentialsAsync(currentId, request.Password))
            return Forbid();

        // Comprobar que la petición contiene un modo de persistencia
        // y que corresponde a un valor definido en el enum PersistenceMode
        if (request.Mode is null || !Enum.IsDefined(request.Mode.Value))
            return BadRequest("Modo de persistencia no válido");
        
        var mode = request.Mode.Value;
        // Localizar el fichero de configuración específico del entorno
        // Si no existe, utilizar el fichero de configuración general
        var settingsFile = $"appsettings.{environment.EnvironmentName}.json";
        var path = Path.Combine(environment.ContentRootPath,settingsFile);

        if (!System.IO.File.Exists(path))
            path = Path.Combine(environment.ContentRootPath, "appsettings.json");
        
        // Cargar el JSON y crear la sección de persistencia si no existe
        // Actualizar el modo de persistencia en el JSON cargado en memoria
        var json = JsonNode.Parse(await System.IO.File.ReadAllTextAsync(path))!.AsObject();
        if (json[PersistenceOptions.SectionName] is null)
            json[PersistenceOptions.SectionName] = new JsonObject();
        json[PersistenceOptions.SectionName]!["Mode"] = mode.ToString();

        // Serializar el objeto JSON actualizado con indentación
        // para su posterior escritura en el fichero de configuración
        var jsonString = json.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        
        // Ejecutar el cambio efectivo de persistencia antes de guardar
        // la configuración, garantizando que la transición se ha completado
        persistenceService.ChangeMode(mode);

        try
        {
            // Guardar la configuración actualizada para futuros arranques.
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

    // Comprobar si existen cambios pendientes de guardar en la base de datos durante el modo desconectado
    [HttpGet(Endpoints.Persistence.HasChanges)]
    public IActionResult HasChanges()
    {
        return Ok(persistenceService.HasChanges());
    }

    // Guardar los cambios pendientes del DataSet en la base de datos cuando el sistema está en modo desconectado.
    [HttpPost(Endpoints.Persistence.Save)]
    public IActionResult SaveChanges()
    {
        persistenceService.SaveChanges();
        return NoContent();
    }

    // Deshacer la última operación registrada en el historial de cambios del modo desconectado.
    [HttpPost(Endpoints.Persistence.Undo)]
    public IActionResult UndoLastChange()
    {
        return persistenceService.UndoLastChange() ? NoContent() : Conflict("No se puede desahacer la operación");
    }
}