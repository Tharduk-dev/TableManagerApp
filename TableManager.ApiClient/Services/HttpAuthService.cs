using System.Text;
using System.Net.Http.Headers;
using Newtonsoft.Json;
using TableManager.Contracts.Routing;


namespace TableManager.ApiClient.Services;

/// <summary>
/// Cliente HTTP de autenticación.
/// Solicita el JWT y configura la cabecera Bearer del HttpClient compartido con el resto de servicios
/// </summary>
/// <param name="client">Cliente HTTP utilizado para comunicarse con la API</param>
public class HttpAuthService(HttpClient client)
{
    // Enviar las credenciales como JSON y recuperar el token devuelto por la API
    public async Task<string?> LoginAsync(string username, string password)
    {
        var credenciales = new { UserName = username, Password = password };
        var json = JsonConvert.SerializeObject(credenciales);
        using var data = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(Endpoints.Auth.BasePath, data);
        // No iniciar sesión si la API rechaza las credenciales o devuelve un error
        if (!response.IsSuccessStatusCode) return null;
        
        var result = await response.Content.ReadAsStringAsync(); 
        var tokenResponse = JsonConvert.DeserializeObject<dynamic>(result);
        return tokenResponse == null ? null : (string?)tokenResponse.token;
    }

    // Comprobar que el JWT permite acceder a un endpoint protegido
    public async Task<bool> CheckAsync(string token)
    {
        // Añadir Bearer a las cabeceras predeterminadas para las siguientes peticiones del cliente
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.GetAsync(Endpoints.Auth.CheckPath);
        return response.IsSuccessStatusCode;
    }
    
    // Retirar la cabecera de autenticación del HttpClient; no revoca el JWT en el servidor
    public void Logout()
    {
        client.DefaultRequestHeaders.Authorization = null;
    }
}