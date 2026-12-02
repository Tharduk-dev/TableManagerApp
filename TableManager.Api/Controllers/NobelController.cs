using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TableManager.Contracts.Routing;
using TableManager.Modelo;
using TableManager.Repositorio.Interfaces;

namespace TableManager.Api.Controllers;

[ApiController]
[Authorize]
[Route(Endpoints.Nobel.BasePath)]
public class NobelController(INobelDao dao) : Controller
{
    [HttpGet(Endpoints.Nobel.GetAll)]
    public async Task<ActionResult<List<NobelDto>>> GetAll()
    {
        return Ok(await dao.GetAllAsync());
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
        await dao.InsertAsync(dto);
        return Ok(dto);
    }

    [HttpPut(Endpoints.Nobel.Update)]
    public async Task<ActionResult<NobelDto>> Update([FromBody] NobelDto dto)
    {
        await dao.UpdateAsync(dto);
        return Ok(dto);
    }

    [HttpDelete(Endpoints.Nobel.Delete)]
    public async Task<ActionResult<NobelDto>> Delete([FromBody] NobelDto dto)
    {
        await dao.DeleteAsync(dto);
        return Ok(dto);
    }

    [HttpGet(Endpoints.Nobel.GetAll)]
    public async Task<ActionResult<List<NobelDto>>> GetAllNobel()
    {
        var nobelList = await dao.GetAllAsync();
        return Ok(nobelList);
    }
}