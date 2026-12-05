using System.Net;
using System.Net.Http.Json;
using TableManager.Contracts.Routing;
using TableManager.Modelo;

namespace TableManager.ApiClient.Services;

public class HttpNobelService(HttpClient client)
{
    public async Task<List<NobelDto>?> GetAllAsync()
    {
        return await client.GetFromJsonAsync<List<NobelDto>>(Endpoints.Nobel.GetAllPath);
    }

    public async Task<NobelDto?> GetByIdAsync(int id)
    {
        using var response = await client.GetAsync(Endpoints.Nobel.GetByIdPath(id));
        if (response.StatusCode == HttpStatusCode.NotFound) return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<NobelDto>();
    }
    
    public async Task<(bool Success, HttpStatusCode HttpStatusCode, NobelDto? Created)> CreateAsync(NobelDto nobel)
    {
        using var response = await client.PostAsJsonAsync(Endpoints.Nobel.CreatePath, nobel);
        var created = response.IsSuccessStatusCode
            ? await response.Content.ReadFromJsonAsync<NobelDto>()
            : null;

        return (response.IsSuccessStatusCode, response.StatusCode, created);
    }

    public Task<HttpResponseMessage> UpdateAsync(int id, NobelDto nobel)
    {
        return client.PutAsJsonAsync(Endpoints.Nobel.UpdatePath(id), nobel);
    }

    public Task<HttpResponseMessage> DeleteAsync(int id)
    {
        return client.DeleteAsync(Endpoints.Nobel.DeletePath(id));
    }
    
    
}