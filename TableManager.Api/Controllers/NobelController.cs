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

[ApiController]
[Authorize]
[Route(Endpoints.Nobel.BasePath)]
public class NobelController(
    INobelDao dao, 
    NobelCsvService csvService,
    AuthService authService
) : Controller
{
    [HttpGet(Endpoints.Nobel.GetAll)]
    public async Task<ActionResult<PagedResult<NobelDto>>> GetAll([FromQuery] NobelQuery query)
    {
        return Ok(await dao.QueryAsync(query));
    }

    [HttpGet(Endpoints.Nobel.GetById)]
    public async Task<ActionResult<NobelDto>> GetById(int id)
    {
        var nobel = await dao.GetByIdAsync(id);
        if (nobel is null) return NotFound();
        return Ok(nobel);
    }

    [HttpPost(Endpoints.Nobel.Create)]
    public async Task<ActionResult<NobelDto>> Create([FromBody] NobelDto dto)
    {
        if (dto.Id != 0)
            return BadRequest("No se puede asignar un ID manualmente");
        
        await dao.InsertAsync(dto);
        return Ok(dto);
    }

    [HttpPut(Endpoints.Nobel.Update)]
    public async Task<ActionResult<NobelDto>> Update(int id, [FromBody] NobelDto dto)
    {
        if (id != dto.Id)
            return BadRequest("Los ids no coinciden");
        if (await dao.GetByIdAsync(dto.Id) is null)
            return NotFound("No existe ningun nobel con ese id");
        
        await dao.UpdateAsync(dto);
        return Ok(dto);
    }

    [HttpDelete(Endpoints.Nobel.Delete)]
    public async Task<ActionResult<NobelDto>> Delete(int id)
    {
        var nobel = await dao.GetByIdAsync(id);
        if (nobel is null) return NotFound();
        await dao.DeleteAsync(nobel);
        return NoContent();
    }

    [HttpPost(Endpoints.Nobel.ValidateCsv)]
    public IActionResult ValidateCsv(IFormFile file)
    {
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

    [HttpPost(Endpoints.Nobel.ImportCsv)]
    public async Task<IActionResult> ImportCsv(IFormFile file, [FromForm] ImportMode? mode, [FromForm] string password)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentId)) 
            return Unauthorized();
        
        if (!await authService.ValidateCredentialsAsync(currentId, password))
            return Forbid();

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

        var count = await dao.ImportAsync(nobels, mode.Value);
        return Ok(new {Count = count});
    }
}