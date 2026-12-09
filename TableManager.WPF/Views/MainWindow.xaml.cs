using System.Windows;
using System.Windows.Media;

using TableManager.Modelo;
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
    private readonly HttpUserService _user;
    private readonly HttpChatService _chat;
    private AssistantView? _assistant;
    private readonly string _username;
    
    public MainWindow(
        string username, 
        HttpNobelService nobel, 
        HttpPersistenceService persistence, 
        HttpUserService user,
        HttpChatService chat)
    {
        InitializeComponent();

        _nobel = nobel;
        _persistence = persistence;
        _user = user;
        _username = username;
        _chat = chat;
        CurrentUserTextBlock.Text = username;

        ShowHome();
        
        // Se suscribe el programa al evento Loaded
        Loaded += async (_, _) => { await RefreshPersistenceModeAsync(); };
    }
    
    private void ShowHome()
    {
        PageTitleTextBlock.Text = "Inicio";
        MainContent.Content = new HomeView();
    }
    
    // Consultar el modo de persistencia efectivo del servidor.
    public async Task RefreshPersistenceModeAsync()
    {
        try { UpdatePersistenceMode(await _persistence.GetModeAsync()); }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            UpdatePersistenceMode(null);
        }
    }

    // Reutilizar la actualización visual cuando Configuración ya ha consultado el modo.
    private void UpdatePersistenceMode(PersistenceMode? mode)
    {
        PersistenceModeTextBlock.Text = mode switch
        {
            PersistenceMode.Connected => "Conectado",
            PersistenceMode.Disconnected => "Desconectado",
            _ => "Desconocido"
        };

        var brush = (Brush)FindResource(mode switch
        {
            PersistenceMode.Connected => "SuccessBrush",
            PersistenceMode.Disconnected => "WarningBrush",
            _ => "ErrorBrush"
        });

        PersistenceModeTextBlock.Foreground = brush;
        PersistenceModeIndicator.Fill = brush;
    }

    private async void HomeButton_Click(object sender, RoutedEventArgs e)
    {
        ShowHome();
        await RefreshPersistenceModeAsync();
    }

    private async void NobelButton_Click(object sender, RoutedEventArgs e)
    {
        PageTitleTextBlock.Text = "Premios Nobel";
        var master = new NobelListView(_nobel);
        master.DetailRequested += nobel => ShowNobelDetail(master, nobel);
        MainContent.Content = master;
        await RefreshPersistenceModeAsync();
    }

    private void ConfigurationButton_Click(object sender, RoutedEventArgs e)
    {
        PageTitleTextBlock.Text = "Configuración";
        var configuration = new ConfigurationView(_nobel, _persistence, _chat);
        configuration.ModeChanged += mode =>
        {
            if (ReferenceEquals(MainContent.Content, configuration)) UpdatePersistenceMode(mode);
        };
        MainContent.Content = configuration;
    }

    private async void UsersButton_Click(object sender, RoutedEventArgs e)
    {
        PageTitleTextBlock.Text = "Usuarios";
        MainContent.Content = new UsersView(_user, _username);
        await RefreshPersistenceModeAsync();
    }

    private async void AssistantButton_Click(object sender, RoutedEventArgs e)
    {
        PageTitleTextBlock.Text = "Asistente IA";
        _assistant ??= new AssistantView(_chat);
        MainContent.Content = _assistant;
        await RefreshPersistenceModeAsync();
    }

    private void LogoutButton_Click(object sender, RoutedEventArgs e)
    {
        LogoutRequested?.Invoke();
    }
    
    // Mostrar el detalle conservando la instancia del Master.
    private void ShowNobelDetail(NobelListView master, NobelDto? nobel)
    {
        if (!ReferenceEquals(MainContent.Content, master)) return;

        var detail = new NobelDetailView(_nobel, nobel);
        detail.Finished += async refresh =>
        {
            if (!IsLoaded || !ReferenceEquals(MainContent.Content, detail)) return;

            PageTitleTextBlock.Text = "Premios Nobel";
            MainContent.Content = master;
            NavigationPanel.IsEnabled = true;

            if (refresh) await master.RefreshAsync();
        };

        NavigationPanel.IsEnabled = false;

        PageTitleTextBlock.Text = nobel is null
            ? "Nuevo registro"
            : "Editar registro";

        MainContent.Content = detail;
    }
}
