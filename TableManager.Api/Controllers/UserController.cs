using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using TableManager.Api.Services;
using TableManager.Contracts.DTOs;
using TableManager.Contracts.Routing;
using TableManager.Repositorio.Interfaces;

namespace TableManager.Api.Controllers;

[ApiController]
[Authorize]
[Route(Endpoints.User.BasePath)]
public class UserController(IUserDao userDao, AuthService authService) : ControllerBase
{
    [HttpGet(Endpoints.User.GetAll)]
    public async Task<ActionResult<List<UserDto>>> GetAll()
    {
        var userList = await userDao.GetAllAsync();
        var result = userList.Select(u => new UserDto(u.Id, u.UserName, u.IsActive)).ToList();
        return Ok(result);
    }

    [HttpPost(Endpoints.User.Create)]
    public async Task<ActionResult<UserDto>> Create([FromBody] UserCreateRequest request)
    {
        if (!await authService.ValidateCredentialsAsync(User.Identity?.Name, request.CurrentPassword))
            return Forbid();
        
        var user = await authService.CreateUserAsync(request.UserName, request.Password);
        if (user is null) return Conflict("El usuario ya existe");
        
        return Ok(new UserDto(user.Id, user.UserName, user.IsActive));
    }

    [HttpPost(Endpoints.User.ChangeStatus)]
    public async Task<IActionResult> ChangeStatus(int id, [FromBody] UserChangeStatusRequest request)
    {
        var username = User.Identity?.Name;
        if (!await authService.ValidateCredentialsAsync(username, request.CurrentPassword)) return Forbid();

        var user = await userDao.GetByIdAsync(id);
        if (user is null) return NotFound("Usuario no encontrado");

        var currentUser = await userDao.GetByUserNameAsync(username!);
        if (currentUser is null) return Forbid();
        if (user.Id == currentUser.Id && request.IsActive == false)
            return BadRequest("No puedes desactivar tu propio usuario");

        user.IsActive = request.IsActive!.Value;
        await userDao.UpdateAsync(user);
        return NoContent();
    }

    [HttpPost(Endpoints.User.ChangePassword)]
    public async Task<IActionResult> ChangePassword([FromBody] UserChangePasswordRequest request)
    {
        var changed = await authService
            .ChangePasswordAsync(
                User.Identity?.Name, 
                request.CurrentPassword, 
                request.NewPassword
            );
        
        if (!changed) return Forbid();
        return NoContent();
    }
}