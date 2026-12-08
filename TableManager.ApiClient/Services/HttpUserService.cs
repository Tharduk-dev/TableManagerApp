using System.Net.Http.Json;
using TableManager.Contracts.DTOs;
using TableManager.Contracts.Routing;

namespace TableManager.ApiClient.Services;

/// <summary>
/// Cliente HTTP de gestión de usuarios. Utiliza los contratos compartidos con la API
/// </summary>
/// <param name="client">HttpClient compartido con la autenticación configurada</param>
public class HttpUserService(HttpClient client)
{
    // Obtener el listado de usuarios mediante el DTO público
    public async Task<List<UserDto>> GetAllAsync()
    {
        return await client.GetFromJsonAsync<List<UserDto>>(Endpoints.User.GetAllPath)
            ?? throw new InvalidOperationException("Respuesta de usuarios no válida");
    }

    // Enviar los datos de la nueva cuenta y la contraseña del usuario que confirma la operación
    public Task<HttpResponseMessage> CreateAsync(string userName, string password, string currentPassword)
    {
        var request = new UserCreateRequest{UserName = userName, Password = password, CurrentPassword = currentPassword};
        return client.PostAsJsonAsync(Endpoints.User.CreatePath, request);
    }

    // Solicitar la activación o desactivación del usuario identificado en la ruta
    public Task<HttpResponseMessage> ChangeStatusAsync(int id, bool isActive, string currentPassword)
    {
        var request = new UserChangeStatusRequest { IsActive = isActive, CurrentPassword = currentPassword };
        return client.PutAsJsonAsync(Endpoints.User.ChangeStatusPath(id), request);
    }

    // Cambiar la contraseña propia sin enviar un ID: la API lo obtiene del JWT
    public Task<HttpResponseMessage> ChangePasswordAsync(string currentPassword, string newPassword)
    {
        var request = new UserChangePasswordRequest { CurrentPassword = currentPassword, NewPassword = newPassword };
        return client.PutAsJsonAsync(Endpoints.User.ChangePasswordPath, request);
    }
}