using System.Windows;

namespace TableManager.WPF.Views;

/// <summary>
/// Ventana principal y contenedor de las vistas de TableManager
/// </summary>
public partial class MainWindow : Window
{
    public event Action? LogoutRequested;
    
    public MainWindow(string username)
    {
        InitializeComponent();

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
        MainContent.Content = new NobelListView();
    }

    private void LogoutButton_Click(object sender, RoutedEventArgs e)
    {
        LogoutRequested?.Invoke();
    }
}