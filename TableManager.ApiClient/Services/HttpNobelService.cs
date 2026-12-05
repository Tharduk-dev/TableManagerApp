using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using TableManager.Contracts.DTOs;
using TableManager.Modelo;
using TableManager.Contracts.Routing;
using TableManager.Contracts.Enums;

namespace TableManager.ApiClient.Services;

public class HttpNobelService(HttpClient client)
{
    public async Task<PagedResult<NobelDto>?> GetAllAsync(NobelQuery? query = null)
    {
        query ??= new NobelQuery();

        var parameters = new List<string>
        {
            $"page={query.Page}",
            $"pageSize={query.PageSize}",
        };

        void AddFilter(string name, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                parameters.Add($"{name}={Uri.EscapeDataString(value)}");
        }
        
        AddFilter("year", query.Year?.ToString(CultureInfo.InvariantCulture));
        AddFilter("country", query.Country);
        AddFilter("name", query.Name);
        AddFilter("category", query.Category);
        AddFilter("sex", query.Sex);

        var url = $"{Endpoints.Nobel.GetAllPath}?{string.Join('&', parameters)}";
        return await client.GetFromJsonAsync<PagedResult<NobelDto>>(url)
               ?? throw new InvalidDataException("Respuesta de la API incorrecta");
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

    public async Task<HttpResponseMessage> ValidateCsvAsync(byte[] file, string fileName)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(file), "file", fileName);
        return await client.PostAsync(Endpoints.Nobel.ValidateCsvPath, content);
    }

    public async Task<HttpResponseMessage> ImportCsvAsync(byte[] file, string fileName, ImportMode mode, string password)
    {
        using var content = new MultipartFormDataContent();
        
        content.Add(new ByteArrayContent(file), "file", fileName);
        content.Add(new StringContent(mode.ToString()), "mode");
        content.Add(new StringContent(password), "password");
        
        return await client.PostAsync(Endpoints.Nobel.ImportCsvPath, content);
    }
    
    
}