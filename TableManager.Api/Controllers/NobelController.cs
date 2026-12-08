using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.VisualBasic.FileIO;
using Microsoft.AspNetCore.Authorization;

using TableManager.Modelo;
using TableManager.Api.Services;
using TableManager.Contracts.DTOs;
using TableManager.Contracts.Enums;
using TableManager.Contracts.Routing;
using TableManager.Repositorio.Interfaces;

namespace TableManager.Api.Controllers;

/// <summary>
/// Controlador de los premios Nobel.
/// Expone las operaciones CRUD, las consultas paginadas y la validación e importación de ficheros CSV
/// </summary>
/// <param name="dao">DAO seleccionado según el modo de persistencia activo</param>
/// <param name="csvService">Servicio de lectura y validación del CSV</param>
/// <param name="authService">Servicio de confirmación de credenciales</param>
[ApiController]
[Authorize]
[Route(Endpoints.Nobel.BasePath)]
public class NobelController(
    INobelDao dao, 
    NobelCsvService csvService,
    AuthService authService
) : Controller
{
    // Consultar un registro por su identificador interno; devolver 404 si no existe
    [HttpGet(Endpoints.Nobel.GetById)]
    public async Task<ActionResult<NobelDto>> GetById(int id)
    {
        var nobel = await dao.GetByIdAsync(id);
        if (nobel is null) return NotFound();
        return Ok(nobel);
    }
    
    // Consultar los registros aplicando los filtros y la paginación recibidos en la URL
    [HttpGet(Endpoints.Nobel.GetAll)]
    public async Task<ActionResult<PagedResult<NobelDto>>> GetAll([FromQuery] NobelQuery query)
    {
        return Ok(await dao.QueryAsync(query));
    }

    // Recuperar un registro representativo de cada galardonado
    [HttpGet(Endpoints.Nobel.GetLaureates)]
    public async Task<ActionResult<List<NobelDto>>> GetLaureates()
    {
        var nobelList = await dao.GetAllAsync();
        var laureateList = nobelList.Where(n => n.LaureateId > 0)
            .GroupBy(n => n.LaureateId)
            .Select(g => g.OrderByDescending(n => n.Year).ThenBy(n => n.Id).First())
            .OrderBy(n => n.FullName)
            .ToList();
        
        return Ok(laureateList);
    }

    // Crear un registro utilizando el identificador asignado por la persistencia
    // reutilizando o no el galardonado (LaureateId)
    [HttpPost(Endpoints.Nobel.Create)]
    public async Task<ActionResult<NobelDto>> Create([FromBody] NobelDto dto)
    {
        // Impedir que el cliente imponga el identificador del nuevo registro
        if (dto.Id != 0)
            return BadRequest("No se puede asignar un ID manualmente");
        
        if (dto.LaureateId < 0)
            return BadRequest("ID de galardonado incorrecto");

        if (!await dao.InsertAsync(dto))
            return BadRequest("El galardonado no existe");
        
        return Ok(dto);
    }

    // Modificar un registro existente conservando los identificadores
    [HttpPut(Endpoints.Nobel.Update)]
    public async Task<ActionResult<NobelDto>> Update(int id, [FromBody] NobelDto dto)
    {
        // Comprobar que la ruta y el objeto recibido identifican el mismo registro
        if (id != dto.Id)
            return BadRequest("Los ids no coinciden");

        var original = await dao.GetByIdAsync(id);
        if (original is null) return NotFound("No existe ningun Nobel con ese ID");
        if (original.LaureateId != dto.LaureateId) return BadRequest("ID de galardonado no se puede modificar");
        
        await dao.UpdateAsync(dto);
        return Ok(dto);
    }

    // Eliminar un registro existente y devolver 204 si la operación se completa
    [HttpDelete(Endpoints.Nobel.Delete)]
    public async Task<ActionResult<NobelDto>> Delete(int id)
    {
        var nobel = await dao.GetByIdAsync(id);
        if (nobel is null) return NotFound();
        await dao.DeleteAsync(nobel);
        return NoContent();
    }

    // Validar el fichero y devolver el número de registros sin modificar la persistencia
    [HttpPost(Endpoints.Nobel.ValidateCsv)]
    public IActionResult ValidateCsv(IFormFile file)
    {
        // Comprobar que el fichero contiene datos y tiene extensión CSV
        if (file.Length == 0)
            return BadRequest("El fichero está vacío");
        if (!Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            return BadRequest("El fichero debe ser CSV");

        try
        {
            using var stream = file.OpenReadStream();
            var nobels = csvService.Read(stream);
            
            return Ok(new {Count = nobels.Count});
        }
        catch (Exception e) when (e is InvalidDataException or MalformedLineException)
        {
            return BadRequest(e.Message);
        }
    }

    // Importar el CSV mediante el DAO activo después de comprobar las credenciales
    [HttpPost(Endpoints.Nobel.ImportCsv)]
    public async Task<IActionResult> ImportCsv(IFormFile file, [FromForm] ImportMode? mode, [FromForm] string password)
    {
        // Recuperar el ID del usuario autenticado desde el JWT
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentId)) 
            return Unauthorized();
        
        // Confirmar la contraseña antes de realizar una importación que modifica los datos
        if (!await authService.ValidateCredentialsAsync(currentId, password))
            return Forbid();

        // Comprobar que se ha recibido un modo de importación válido
        if (mode is null)
            return BadRequest("Modo de importación incorrecto");
        if (!Enum.IsDefined(mode.Value))
            return BadRequest("Modo de importación incorrecto");

        if (file is null)
            return BadRequest("Fichero vacío");
        if (file.Length == 0)
            return BadRequest("Fichero vacío");

        if (!Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
            return BadRequest("El fichero debe ser un CSV");

        // Leer y validar el fichero completo antes de modificar los datos almacenados
        List<NobelDto> nobels;

        try
        {
            using var stream = file.OpenReadStream();
            nobels = csvService.Read(stream);
        }
        catch (Exception e) when (e is InvalidDataException or MalformedLineException)
        {
            return BadRequest(e.Message);
        }

        // Delegar la importación en el DAO sin depender del mecanismo de persistencia
        var count = await dao.ImportAsync(nobels, mode.Value);
        return Ok(new {Count = count});
    }
}