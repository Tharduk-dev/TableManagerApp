using System.Net.Http.Json;
using TableManager.Contracts.DTOs;
using TableManager.Contracts.Routing;

namespace TableManager.ApiClient.Services;

public class HttpUserService(HttpClient client)
{
    public async Task<List<UserDto>> GetAllAsync()
    {
        return await client.GetFromJsonAsync<List<UserDto>>(Endpoints.User.GetAllPath)
            ?? throw new InvalidOperationException("Respuesta de usuarios no válida");
    }

    public Task<HttpResponseMessage> CreateAsync(string userName, string password, string currentPassword)
    {
        var request = new UserCreateRequest{UserName = userName, Password = password, CurrentPassword = currentPassword};
        return client.PostAsJsonAsync(Endpoints.User.CreatePath, request);
    }

    public Task<HttpResponseMessage> ChangeStatusAsync(int id, bool isActive, string currentPassword)
    {
        var request = new UserChangeStatusRequest { IsActive = isActive, CurrentPassword = currentPassword };
        return client.PutAsJsonAsync(Endpoints.User.ChangeStatusPath(id), request);
    }

    public Task<HttpResponseMessage> ChangePasswordAsync(int id, string currentPassword, string newPassword)
    {
        var request = new UserChangePasswordRequest { CurrentPassword = currentPassword, NewPassword = newPassword };
        return client.PutAsJsonAsync(Endpoints.User.ChangePasswordPath, request);
    }
}