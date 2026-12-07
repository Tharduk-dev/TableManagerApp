using System.Windows;
using System.Windows.Media;

using TableManager.Contracts.Enums;
using TableManager.ApiClient.Services;

namespace TableManager.WPF.Views;

/// <summary>
/// Ventana principal y contenedor de las vistas de TableManager
/// </summary>
public partial class MainWindow : Window
{
    public event Action? LogoutRequested;
    private readonly HttpNobelService _nobel;
    private readonly HttpPersistenceService _persistence;
    
    public MainWindow(string username, HttpNobelService nobel, HttpPersistenceService persistence)
    {
        InitializeComponent();

        _nobel = nobel;
        _persistence = persistence;
        CurrentUserTextBlock.Text = username;

        ShowHome();
        
        // Se suscribe el programa al evento Loaded
        Loaded += async  (_, _) => { await RefreshPersistenceModeAsync(); };
    }
    
    private void ShowHome()
    {
        PageTitleTextBlock.Text = "Inicio";
        MainContent.Content = new HomeView();
    }
    
    // Consultar el modo de persistencia efectivo del servidor.
    public async Task RefreshPersistenceModeAsync()
    {
        try
        {
            var mode = await _persistence.GetModeAsync();

            var connected = mode == PersistenceMode.Connected;

            PersistenceModeTextBlock.Text = connected
                ? "Conectado"
                : "Desconectado";

            var brush = (Brush)FindResource(
                connected ? "SuccessBrush" : "WarningBrush");

            PersistenceModeTextBlock.Foreground = brush;
            PersistenceModeIndicator.Fill = brush;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);

            PersistenceModeTextBlock.Text = "Modo desconocido";

            var brush = (Brush)FindResource("ErrorBrush");

            PersistenceModeTextBlock.Foreground = brush;
            PersistenceModeIndicator.Fill = brush;
        }
    }

    private async void HomeButton_Click(object sender, RoutedEventArgs e)
    {
        ShowHome();
        await RefreshPersistenceModeAsync();
    }

    private async void NobelButton_Click(object sender, RoutedEventArgs e)
    {
        PageTitleTextBlock.Text = "Premios Nobel";
        MainContent.Content = new NobelListView(_nobel);
        await RefreshPersistenceModeAsync();
    }

    private void LogoutButton_Click(object sender, RoutedEventArgs e)
    {
        LogoutRequested?.Invoke();
    }
}