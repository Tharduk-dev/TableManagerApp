using System.Diagnostics;
using System.Text;
using System.Text.Json.Serialization;
using Newtonsoft.Json;
using JsonConverter = System.Text.Json.Serialization.JsonConverter;

namespace Consola;

class Program
{
    static readonly HttpClient Client = new HttpClient();
    private static string jwtToken = "";
    
    
    static async Task Main(string[] args)
    {
        while (true)
        {
            Console.Clear();
            Console.WriteLine("Bienvenido a TableManager");
            Console.WriteLine("Elige una opción:");
            Console.WriteLine("1. Entrar");
            Console.WriteLine("2. Salir");
            
            
            var opcion = Console.ReadLine();
            switch (opcion)
            {
                case "1":
                    await Entrar();
                    break;
                case "2":
                    Console.WriteLine("Hasta pronto");
                    return;
                default:
                    Console.WriteLine("Opción no válida");
                    break;
            }

        }
    }

    private static async Task Entrar()
    {
        Console.WriteLine("Autenticando...");
        var autenticado = await Autenticar();

        if (!autenticado) return;
        if (string.IsNullOrEmpty(jwtToken))
        {
            Console.WriteLine("No se ha obtenido un token válido");
            return;
        }
        
        Client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", jwtToken);
        
        var response = await Client.GetAsync("https://localhost:7112/api/auth/check");
        if (response.IsSuccessStatusCode)
        {
            Console.WriteLine("Bienvenido a TableManager");
        }
        else
        {
            Console.WriteLine("Error de autenticacion");
        }
    }
    
    private static async Task<bool> Autenticar()
    {
        Console.WriteLine("Nombre de usuario: ");
        var username = Console.ReadLine();
        Console.WriteLine("Contraseña: ");
        var password = Console.ReadLine();

        var credenciales = new { UserName = username, Password = password };
        string? json = JsonConvert.SerializeObject(credenciales);
        StringContent? data = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await Client.PostAsync("https://localhost:7112/api/auth", data);
        if (response.IsSuccessStatusCode)
        {
            var result = await response.Content.ReadAsStringAsync();
            var tokenResponse = JsonConvert.DeserializeObject<dynamic>(result);
            if (tokenResponse == null) return false;
            jwtToken = tokenResponse.token;
            return true;
        }
        Console.WriteLine("Error de autenticación");
        return false;
    }
}