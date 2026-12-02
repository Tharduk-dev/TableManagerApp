using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TableManager.Api.Services;
using TableManager.Contracts.DTOs;
using TableManager.Contracts.Routing;

namespace TableManager.Api.Controllers;

[ApiController]
[Route(Endpoints.Auth.BasePath)]
public class AuthController(ITokenService tokenService, AuthService authService) : ControllerBase
{
    [HttpPost()]
    public IActionResult Authenticate([FromBody] UserCredentials credentials)
    {
        if (!authService.ValidateCredentials(credentials.UserName, credentials.Password))
            return Unauthorized("Credenciales no válidas");
        
        var token = tokenService.GenerateToken(credentials.UserName);
        return Ok(new { token });
    }

    [Authorize]
    [HttpGet(Endpoints.Auth.Check)]
    public IActionResult Check()
    {
        return Ok(User.Identity?.Name);
    }
}