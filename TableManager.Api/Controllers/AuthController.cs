using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TableManager.Api.Services;
using TableManager.Contracts.DTOs;
using TableManager.Contracts.Routing;

namespace TableManager.Api.Controllers;

/// <summary>
/// Controlador de autenticación.
/// Emite el JWT tras validar las credenciales y permite comprobar que el token sigue siendo aceptado por la API
/// </summary>
/// <param name="tokenService">Servicio de generación de tokens JWT</param>
/// <param name="authService">Servicio de autenticación de usuarios</param>
[ApiController]
[Route(Endpoints.Auth.BasePath)]
public class AuthController(TokenService tokenService, AuthService authService) : ControllerBase
{
    // Recibir las credenciales de acceso sin exigir todavía un JWT
    [HttpPost()]
    public async Task<IActionResult> Authenticate([FromBody] UserCredentials credentials)
    {
        // Validar el usuario contra la base de datos antes de emitir el token
        var user = await authService.AuthenticateAsync(credentials.UserName, credentials.Password);
           
        if (user is null) return Unauthorized("Credenciales no válidas");
        
        // Generar el token con la identidad real del usuario autenticado
        var token = tokenService.GenerateToken(user);
        return Ok(new { token });
    }

    // Comprobar el acceso a un endpoint protegido y devolver el nombre del usuario
    [Authorize]
    [HttpGet(Endpoints.Auth.Check)]
    public IActionResult Check()
    {
        return Ok(User.Identity?.Name);
    }
}