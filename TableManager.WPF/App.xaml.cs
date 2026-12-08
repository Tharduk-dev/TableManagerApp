using System.Net.Http;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using TableManager.ApiClient.Options;
using TableManager.ApiClient.Services;
using TableManager.WPF.Views;

namespace TableManager.WPF;

public partial class App : Application
{
    private IHost? _host;
    private HttpClient? _client;
    
    protected override async void OnStartup(StartupEventArgs e)
    {
        // Forzar el renderizado por software para probar la compatibilidad gráfica con CrossOver
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        base.OnStartup(e);

        try
        {
            // Cargar la conf. dsede el directorio de ejecución
            var builder = Host.CreateApplicationBuilder(
                new HostApplicationBuilderSettings
                {
                    Args = e.Args,
                    ContentRootPath = AppContext.BaseDirectory
                }
            );
            
            // Configuración de las opciones de la API
            builder.Services.AddOptions<ApiOptions>()
                .Bind(builder.Configuration.GetRequiredSection(ApiOptions.SectionName))
                .Validate(o =>
                    Uri.TryCreate(o.BaseUrl, UriKind.Absolute, out var uri)
                    && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps),
                    "Invalid BaseUrl"
                ).ValidateOnStart();
            
            // Configurar el cliente HTTP
            builder.Services.AddHttpClient("TableManager", (services, client) =>
            {
                var options = services.GetRequiredService<IOptions<ApiOptions>>().Value;
                client.BaseAddress = new Uri(options.BaseUrl);
            });
            
            _host = builder.Build();
            await _host.StartAsync();
            
            // Crear un cliente HTTP compartido
            _client = _host.Services.GetRequiredService<IHttpClientFactory>().CreateClient("TableManager");
            
            var auth = new HttpAuthService(_client);
            
            ShowLogin(auth);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Error al iniciar TableManager:\n{ex.Message}",
                "TableManager",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Shutdown();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _client?.Dispose();
        _host?.Dispose();
        
        base.OnExit(e);
    }
    
    private void ShowLogin(HttpAuthService auth)
    {
        var previousWindow = MainWindow;
        var login = new LoginWindow(auth);
        login.LoginSucceeded += username => ShowMainWindow(auth, username);

        MainWindow = login;
        login.Show();
        previousWindow?.Close();
    }

    private void ShowMainWindow(HttpAuthService auth, string username)
    {
        var previousWindow = MainWindow;
        var nobel = new HttpNobelService(_client!);
        var persistence = new HttpPersistenceService(_client!);
        var user = new HttpUserService(_client!);
        var chat = new HttpChatService(_client!);
        
        var window = new Views.MainWindow(username, nobel, persistence, user, chat);
        window.LogoutRequested += () => { auth.Logout(); ShowLogin(auth); };

        MainWindow = window;
        window.Show();
        previousWindow?.Close();
    }
}
