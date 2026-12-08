using System.Net.Http;
using System.Windows;
using System.Windows.Media;
using TableManager.ApiClient.Services;

namespace TableManager.WPF.Views;

/// <summary>
/// Ventana de autenticación de TableManager
/// </summary>
public partial class LoginWindow : Window
{
    private readonly HttpAuthService _auth;
    public event Action<string>? LoginSucceeded;
    
    
    public LoginWindow(HttpAuthService auth)
    {
        InitializeComponent();
        
        _auth = auth;
        
        UsernameTextBox.Focus();
    }

    private async void LoginButton_Click(object sender, RoutedEventArgs e)
    {
        var username = UsernameTextBox.Text.Trim();
        var password = UserPasswordBox.Password;
        
        StatusTextBlock.Text = string.Empty;
        StatusTextBlock.Foreground = (Brush)FindResource("ErrorBrush");
        
        // Validar los campos antes de contactar con la API
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            StatusTextBlock.Text = "Introduce tus credenciales";
            return;
        }
        
        // Evitar nuevas peticiones mientras se realiza el login
        LoginButton.IsEnabled = false;
        UsernameTextBox.IsEnabled = false;
        UserPasswordBox.IsEnabled = false;
        LoginButton.Content = "Autenticando...";

        var authenticated = false;

        try
        {
            _auth.Logout();
            var token = await _auth.LoginAsync(username, password);

            if (string.IsNullOrWhiteSpace(token))
            {
                StatusTextBlock.Text = "No se ha podido iniciar sesión";
                return;
            }
            
            // Validar el token y establecer la cabecera Bearer
            if (!await _auth.CheckAsync(token))
            {
                StatusTextBlock.Text = "No se ha podido validar la sesión";
                return;
            }
            
            authenticated = true;
            StatusTextBlock.Foreground = (Brush)FindResource("SuccessBrush");
            StatusTextBlock.Text = $"Bienvenido, {username}";

        }
        catch (HttpRequestException)
        {
            StatusTextBlock.Text = "No se ha podido conectar con el servidor";
        }
        catch (TaskCanceledException)
        {
            StatusTextBlock.Text = "El servidor ha tardado demasiado en responder";
        }
        finally
        {
            if (!authenticated) _auth.Logout();
            UserPasswordBox.Clear();
            
            LoginButton.IsEnabled = true;
            UsernameTextBox.IsEnabled = true;
            UserPasswordBox.IsEnabled = true;
            LoginButton.Content = "Acceder";
        }
        
        if (authenticated)
            LoginSucceeded?.Invoke(username);
    }
}