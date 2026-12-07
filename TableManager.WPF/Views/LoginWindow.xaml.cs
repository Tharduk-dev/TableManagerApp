using System.Windows;

namespace TableManager.WPF.Views;

/// <summary>
/// Ventana de autenticación de TableManager.
/// </summary>
public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
        UsernameTextBox.Focus();
    }
}