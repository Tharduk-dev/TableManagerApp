using System.Net.Http.Json;
using TableManager.Contracts.DTOs;
using TableManager.Contracts.Enums;
using TableManager.Contracts.Routing;

namespace TableManager.ApiClient.Services;

public class HttpPersistenceService(HttpClient client)
{
    public async Task<PersistenceMode> GetModeAsync()
    {
        using var response = await client.GetAsync(Endpoints.Persistence.GetModePath);
        response.EnsureSuccessStatusCode();

        var mode = await response.Content.ReadAsStringAsync();
        return Enum.Parse<PersistenceMode>(mode.Trim().Trim('"'), true);
    }

    public async Task<bool> HasChangesAsync()
    {
        return await client.GetFromJsonAsync<bool>(Endpoints.Persistence.HasChangesPath);
    }

    public async Task<bool> SaveAsync()
    {
        using var response = await client.PostAsync(Endpoints.Persistence.SavePath, null);
        return response.IsSuccessStatusCode;
    }
    
    public Task<HttpResponseMessage> ChangeModeAsync(PersistenceMode mode, string password)
    {
        var request = new ChangePersistenceRequest { Mode = mode, Password = password };
        return client.PutAsJsonAsync(Endpoints.Persistence.ChangeModePath, request);
    }
    
    public Task<HttpResponseMessage> UndoLastChangeAsync()
    {
        return client.PostAsync(Endpoints.Persistence.UndoPath, null);
    }
}