using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using TableManager.Api.Services;
using TableManager.Contracts.DTOs;
using TableManager.Contracts.Routing;
using TableManager.Repositorio.Interfaces;

namespace TableManager.Api.Controllers;

/// <summary>
/// Controlador de usuarios.
/// Permite consultar, crear, activar o desactivar usuarios y cambiar la contraseña de la propia cuenta
/// </summary>
/// <param name="userDao">DAO de usuarios, siempre conectado a la base de datos.</param>
/// <param name="authService">Servicio de autenticación y gestión de contraseñas.</param>
[ApiController]
[Authorize]
[Route(Endpoints.User.BasePath)]
public class UserController(IUserDao userDao, AuthService authService) : ControllerBase
{
    // Consultar los usuarios sin exponer los hashes de sus contraseñas
    [HttpGet(Endpoints.User.GetAll)]
    public async Task<ActionResult<List<UserDto>>> GetAll()
    {
        var userList = await userDao.GetAllAsync();
        
        // Proyectar las entidades User al contrato público UserDto
        var result = userList.Select(u => new UserDto(u.Id, u.UserName, u.IsActive)).ToList();
        return Ok(result);
    }

    // Crear una cuenta nueva previa confirmación de la contraseña del usuario autenticado
    [HttpPost(Endpoints.User.Create)]
    public async Task<ActionResult<UserDto>> Create([FromBody] UserCreateRequest request)
    {
        // Recuperar el ID del usuario autenticado desde el JWT
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentId)) 
            return Unauthorized();
        
        // Confirmar las credenciales del usuario que solicita la operación
        if (!await authService.ValidateCredentialsAsync(currentId, request.CurrentPassword))
            return Forbid();
        
        // Crear el usuario; si el nombre ya existe, responder con un conflicto
        var user = await authService.CreateUserAsync(request.UserName, request.Password);
        if (user is null) return Conflict("El usuario ya existe");
        
        return Ok(new UserDto(user.Id, user.UserName, user.IsActive));
    }

    // Activar o desactivar la cuenta indicada en la ruta
    [HttpPut(Endpoints.User.ChangeStatus)]
    public async Task<IActionResult> ChangeStatus(int id, [FromBody] UserChangeStatusRequest request)
    {
        // Recuperar el ID del usuario autenticado desde el JWT
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentId)) 
            return Unauthorized();
        
        // Confirmar las credenciales del usuario que solicita la operación
        if (!await authService.ValidateCredentialsAsync(currentId, request.CurrentPassword)) return Forbid();

        // Buscar el usuario objetivo, que puede ser distinto del usuario autenticado
        var user = await userDao.GetByIdAsync(id);
        if (user is null) return NotFound("Usuario no encontrado");
        
        // Impedir que el usuario desactive su propia cuenta
        if (user.Id == currentId && request.IsActive == false)
            return BadRequest("No puedes desactivar tu propio usuario");

        user.IsActive = request.IsActive!.Value;
        await userDao.UpdateAsync(user);
        return NoContent();
    }

    // Cambiar la contraseña de la propia cuenta, no la de un ID enviado por el cliente
    [HttpPut(Endpoints.User.ChangePassword)]
    public async Task<IActionResult> ChangePassword([FromBody] UserChangePasswordRequest request)
    {
        // Recuperar el ID del usuario autenticado desde el JWT
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentId)) 
            return Unauthorized();
        
        // Delegar la verificación de la contraseña actual y la actualización de su hash
        var changed = await authService
            .ChangePasswordAsync(
                currentId, 
                request.CurrentPassword, 
                request.NewPassword
            );
        
        if (!changed) return Forbid();
        return NoContent();
    }
}