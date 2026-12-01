using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TableManager.Api.DTOs;
using TableManager.Api.Routing;
using TableManager.Api.Services;

namespace TableManager.Api.Controllers;

[ApiController]
[Route(Endpoints.Auth.BasePath)]
public class AuthController(ITokenService tokenService) : ControllerBase
{
    [HttpPost()]
    public IActionResult Authenticate([FromBody] UserCredentials credentials)
    {
        var userOk = "admin";
        var passOk = "admin";

        if (credentials.UserName == userOk
            && credentials.Password == passOk
           )
        {
            var token = tokenService.GenerateToken(userOk);
            return Ok(new { token });
        }
        
        return Unauthorized("Credenciales no válidas");
    }

    [Authorize]
    [HttpGet(Endpoints.Auth.Check)]
    public IActionResult Check()
    {
        return Ok();
    }
}