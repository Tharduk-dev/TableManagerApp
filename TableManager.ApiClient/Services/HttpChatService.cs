
using System.Net.Http.Json;

using TableManager.Contracts.DTOs;
using TableManager.Contracts.Enums;
using TableManager.Contracts.Routing;

namespace TableManager.ApiClient.Services;

public class HttpChatService(HttpClient client)
{
    public async Task<ChatResponse> SendMessageAsync(string message, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(message))
            throw new InvalidDataException("No se ha recibido ningún mensaje");
        
        var request = new ChatRequest { Message = message };
        using var response = await client.PostAsJsonAsync(Endpoints.Chat.SendMessagePath, request, cancellationToken);
        
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ChatResponse>(cancellationToken: cancellationToken)
               ?? throw new InvalidDataException("La respuesta del chat no es válida.");
    }

    public async Task<ChatRoutingMode> GetRoutingModeAsync()
    {
        using var response = await client.GetAsync(Endpoints.Chat.RoutingPath);
        response.EnsureSuccessStatusCode();
        var mode = await response.Content.ReadAsStringAsync();
        return Enum.Parse<ChatRoutingMode>(mode.Trim().Trim('"'), true);
    }

    public Task<HttpResponseMessage> ChangeRoutingModeAsync(ChatRoutingMode mode, string password)
    {
        var request = new ChangeChatRoutingRequest { Mode = mode, Password = password };
        return client.PutAsJsonAsync(Endpoints.Chat.RoutingPath, request);
    }

    //Limpiar conversación
    public async Task ClearHistoryAsync(CancellationToken cancellationToken = default)
    {
        using var response = await client.DeleteAsync(Endpoints.Chat.ClearHistoryPath,cancellationToken);

        response.EnsureSuccessStatusCode();
    }
}
