using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using TableManager.Contracts.DTOs;
using TableManager.Modelo;
using TableManager.Contracts.Routing;
using TableManager.Contracts.Enums;

namespace TableManager.ApiClient.Services;

/// <summary>
/// Centraliza las peticiones HTTP de consulta, CRUD y carga de CSV  para reutilizarlas
/// desde las distintas interfaces de usuario.
/// </summary>
/// <param name="client">HttpClient compartido con la autenticación configurada.</param>
public class HttpNobelService(HttpClient client)
{
    
    // Consultar un registro; distinguir un 404 de otros errores HTTP
    public async Task<NobelDto?> GetByIdAsync(int id)
    {
        using var response = await client.GetAsync(Endpoints.Nobel.GetByIdPath(id));
        if (response.StatusCode == HttpStatusCode.NotFound) return null;

        // Propagar los errores HTTP distintos de no encontrado
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<NobelDto>();
    }
    
    // Solicitar una página de registros aplicando los filtros indicados
    public async Task<PagedResult<NobelDto>> GetAllAsync(NobelQuery? query = null)
    {
        // Utilizar los valores predeterminados si no se proporciona una consulta
        query ??= new NobelQuery();

        var parameters = new List<string>
        {
            $"page={query.Page}",
            $"pageSize={query.PageSize}",
        };

        // Añadir únicamente filtros informados y codificar sus valores para la URL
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

        // Construir la URL con los parámetros de consulta y deserializar la respuesta paginada
        var url = $"{Endpoints.Nobel.GetAllPath}?{string.Join('&', parameters)}";
        return await client.GetFromJsonAsync<PagedResult<NobelDto>>(url)
               ?? throw new InvalidDataException("Respuesta de la API incorrecta");
    }
    
    // Obtener el listado de galardonados
    public async Task<List<NobelDto>> GetLaureatesAsync()
    {
        return await client.GetFromJsonAsync<List<NobelDto>>(Endpoints.Nobel.GetLaureatePath)
            ?? throw new InvalidDataException("Respuesta de la API incorrecta");
    }
    
    // Enviar el nuevo registro y devolver el resultado, código HTTP y objeto creado si existe
    public async Task<(bool Success, HttpStatusCode HttpStatusCode, NobelDto? Created)> CreateAsync(NobelDto nobel)
    {
        using var response = await client.PostAsJsonAsync(Endpoints.Nobel.CreatePath, nobel);
        var created = response.IsSuccessStatusCode
            ? await response.Content.ReadFromJsonAsync<NobelDto>()
            : null;

        return (response.IsSuccessStatusCode, response.StatusCode, created);
    }

    // Enviar la modificación mediante PUT y dejar al cliente la gestión de la respuesta
    public Task<HttpResponseMessage> UpdateAsync(int id, NobelDto nobel)
    {
        return client.PutAsJsonAsync(Endpoints.Nobel.UpdatePath(id), nobel);
    }

    // Solicitar la eliminación del registro indicado por ID
    public Task<HttpResponseMessage> DeleteAsync(int id)
    {
        return client.DeleteAsync(Endpoints.Nobel.DeletePath(id));
    }

    // Enviar el fichero como multipart/form-data para validarlo sin importarlo
    public async Task<HttpResponseMessage> ValidateCsvAsync(byte[] file, string fileName)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(file), "file", fileName);
        return await client.PostAsync(Endpoints.Nobel.ValidateCsvPath, content);
    }

    // Enviar el fichero, modo de importación y contraseña como campos del formulario multipart
    public async Task<HttpResponseMessage> ImportCsvAsync(byte[] file, string fileName, ImportMode mode, string password)
    {
        using var content = new MultipartFormDataContent();
        
        content.Add(new ByteArrayContent(file), "file", fileName);
        content.Add(new StringContent(mode.ToString()), "mode");
        content.Add(new StringContent(password), "password");
        
        return await client.PostAsync(Endpoints.Nobel.ImportCsvPath, content);
    }
    
    
}