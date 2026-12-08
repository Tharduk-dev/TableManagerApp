using System.Net.Http.Json;
using TableManager.Contracts.DTOs;
using TableManager.Contracts.Enums;
using TableManager.Contracts.Routing;

namespace TableManager.ApiClient.Services;

/// <summary>
/// Cliente HTTP de gestión del modo de persistencia y las operaciones pendientes en memoria
/// </summary>
/// <param name="client">HttpClient compartido con la autenticación configurada.</param>
public class HttpPersistenceService(HttpClient client)
{
    // Consultar el modo activo y convertir la respuesta al enum PersistenceMode
    public async Task<PersistenceMode> GetModeAsync()
    {
        using var response = await client.GetAsync(Endpoints.Persistence.GetModePath);
        response.EnsureSuccessStatusCode();

        // Eliminar posibles comillas y espacios de la respuesta antes de interpretarla
        var mode = await response.Content.ReadAsStringAsync();
        return Enum.Parse<PersistenceMode>(mode.Trim().Trim('"'), true);
    }

    // Consultar si el DataSet contiene cambios pendientes
    public async Task<bool> HasChangesAsync()
    {
        return await client.GetFromJsonAsync<bool>(Endpoints.Persistence.HasChangesPath);
    }

    // Solicitar el guardado de cambios y comprobar el código de estado HTTP
    public async Task<bool> SaveAsync()
    {
        using var response = await client.PostAsync(Endpoints.Persistence.SavePath, null);
        return response.IsSuccessStatusCode;
    }
    
    // Enviar el modo solicitado y la contraseña de confirmación mediante PUT
    public Task<HttpResponseMessage> ChangeModeAsync(PersistenceMode mode, string password)
    {
        var request = new ChangePersistenceRequest { Mode = mode, Password = password };
        return client.PutAsJsonAsync(Endpoints.Persistence.ChangeModePath, request);
    }
    
    // Solicitar que el backend deshaga la última operación en memoria
    public Task<HttpResponseMessage> UndoLastChangeAsync()
    {
        return client.PostAsync(Endpoints.Persistence.UndoPath, null);
    }
}