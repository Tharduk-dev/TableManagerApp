using System.Windows;

using TableManager.ApiClient.Services;

namespace TableManager.WPF.Views;

/// <summary>
/// Ventana principal y contenedor de las vistas de TableManager
/// </summary>
public partial class MainWindow : Window
{
    public event Action? LogoutRequested;
    private readonly HttpNobelService _nobel;
    
    public MainWindow(string username, HttpNobelService nobel)
    {
        InitializeComponent();

        _nobel = nobel;
        CurrentUserTextBlock.Text = username;

        ShowHome();
    }
    
    private void ShowHome()
    {
        PageTitleTextBlock.Text = "Inicio";
        MainContent.Content = new HomeView();
    }

    private void HomeButton_Click(object sender, RoutedEventArgs e)
    {
        ShowHome();
    }

    private void NobelButton_Click(object sender, RoutedEventArgs e)
    {
        PageTitleTextBlock.Text = "Premios Nobel";
        MainContent.Content = new NobelListView(_nobel);
    }

    private void LogoutButton_Click(object sender, RoutedEventArgs e)
    {
        LogoutRequested?.Invoke();
    }
}