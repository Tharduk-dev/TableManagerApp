
using System.Net.Http.Json;

using TableManager.Contracts.DTOs;
using TableManager.Contracts.Routing;

namespace TableManager.ApiClient.Services;

public class HttpChatService(HttpClient client)
{
    public async Task<ChatResponse> SendMessageAsync(string message, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        var request = new ChatRequest
        {
            Message = message
        };

        using var response = await client.PostAsJsonAsync(Endpoints.Chat.SendMessagePath, request, cancellationToken);

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<ChatResponse>(cancellationToken: cancellationToken)
               ?? throw new InvalidDataException("La respuesta del chat no es válida.");
    }

    //Limpiar conversación
    public async Task ClearHistoryAsync(
    CancellationToken cancellationToken = default)
    {
        using var response = await client.DeleteAsync(
            Endpoints.Chat.ClearHistoryPath,
            cancellationToken);

        response.EnsureSuccessStatusCode();
    }
}
