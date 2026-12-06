using System.Text;
using System.Net.Http.Headers;
using Newtonsoft.Json;
using TableManager.Contracts.Routing;


namespace TableManager.ApiClient.Services;

public class HttpAuthService(HttpClient client)
{
    public async Task<string?> LoginAsync(string username, string password)
    {
        var credenciales = new { UserName = username, Password = password };
        var json = JsonConvert.SerializeObject(credenciales);
        using var data = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(Endpoints.Auth.BasePath, data);
        if (!response.IsSuccessStatusCode) return null;
        
        var result = await response.Content.ReadAsStringAsync(); 
        var tokenResponse = JsonConvert.DeserializeObject<dynamic>(result);
        return tokenResponse == null ? null : (string?)tokenResponse.token;
    }

    public async Task<bool> CheckAsync(string token)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.GetAsync(Endpoints.Auth.CheckPath);
        return response.IsSuccessStatusCode;
    }
    
    public void Logout()
    {
        client.DefaultRequestHeaders.Authorization = null;
    }
}