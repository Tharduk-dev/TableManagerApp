using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TableManager.ApiClient.Services;
using TableManager.Contracts.DTOs;

namespace TableManager.WPF.Views;

/// <summary>Gestión de cuentas a través de la API autenticada.</summary>
public partial class UsersView : UserControl
{
    private readonly HttpUserService _user;
    private readonly string _username;
    private bool _busy;

    public UsersView(HttpUserService user, string username)
    {
        _user = user;
        _username = username;
        InitializeComponent();
        CurrentUserTextBlock.Text = $"Usuario autenticado: {_username}";
    }

    private async void UsersView_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= UsersView_Loaded;
        await RunAsync(async () => { await LoadUsersAsync(); ShowStatus("Usuarios cargados."); });
    }

    private async Task LoadUsersAsync()
    {
        var selectedId = (UsersDataGrid.SelectedItem as UserDto)?.Id;
        var users = await _user.GetAllAsync();
        UsersDataGrid.ItemsSource = users;
        UsersDataGrid.SelectedItem = users.FirstOrDefault(u => u.Id == selectedId);
    }

    private void RefreshActionButtons()
    {
        if (UsersDataGrid is null || ToggleStatusButton is null) return;
        var selected = UsersDataGrid.SelectedItem as UserDto;
        var isSelf = selected is not null && string.Equals(selected.UserName, _username, StringComparison.OrdinalIgnoreCase);
        ToggleStatusButton.IsEnabled = !_busy && selected is not null && !(isSelf && selected.IsActive);
        ToggleStatusButton.Content = selected is null ? "Activar / desactivar" : selected.IsActive ? "Desactivar" : "Activar";
        ToggleStatusButton.Style = (Style)FindResource(selected?.IsActive == true ? "DangerButton" : "PrimaryButton");
    }

    private void UsersDataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RefreshActionButtons();
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        ActionPanel.IsEnabled = !busy;
        RefreshActionButtons();
    }

    private void ShowStatus(string message, bool error = false)
    {
        StatusTextBlock.Text = message;
        StatusTextBlock.Foreground = (Brush)FindResource(error ? "ErrorBrush" : "SuccessBrush");
    }

    private async Task RunAsync(Func<Task> action, bool refresh = false)
    {
        if (_busy) return;
        SetBusy(true);
        StatusTextBlock.Text = "Procesando...";
        StatusTextBlock.Foreground = (Brush)FindResource("TextSecondaryBrush");
        try { await action(); }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        { ShowStatus("Sesión caducada. Vuelve a iniciar sesión.", true); }
        catch (TaskCanceledException)
        { ShowStatus("Tiempo de espera agotado. Comprueba el resultado antes de repetir la operación.", true); }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            ShowStatus("No se ha podido completar la operación.", true);
        }
        finally
        {
            if (refresh)
            {
                try { await LoadUsersAsync(); }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                    ShowStatus(StatusTextBlock.Text + " No se ha podido actualizar el listado.", true);
                }
            }
            SetBusy(false);
        }
    }

    private void ShowResponse(HttpResponseMessage response, string successMessage)
    {
        if (response.IsSuccessStatusCode) { ShowStatus(successMessage); return; }
        ShowStatus(response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Sesión caducada. Vuelve a iniciar sesión.",
            HttpStatusCode.Forbidden => "Contraseña actual incorrecta o acceso denegado.",
            HttpStatusCode.Conflict => "El usuario ya existe.",
            HttpStatusCode.NotFound => "El usuario ya no existe.",
            HttpStatusCode.BadRequest => "Datos no válidos o acción no permitida.",
            _ => $"Error del servidor: {(int)response.StatusCode}."
        }, true);
    }

    private bool ValidatePassword(string password, string confirmation)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 12)
        { ShowStatus("La contraseña nueva debe tener al menos 12 caracteres.", true); return false; }
        if (password != confirmation)
        { ShowStatus("Las contraseñas no coinciden.", true); return false; }
        return true;
    }

    private string? ReadCurrentPassword()
    {
        var password = CurrentPasswordBox.Password;
        if (!string.IsNullOrWhiteSpace(password)) return password;
        ShowStatus("Introduce tu contraseña actual al principio del formulario.", true);
        return null;
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        await RunAsync(async () => { await LoadUsersAsync(); ShowStatus("Listado actualizado."); });
    }

    private async void CreateUserButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var username = NewUsernameTextBox.Text.Trim();
        var password = NewUserPasswordBox.Password;
        if (username.Length < 3 || username.Length > 100)
        { ShowStatus("El nombre de usuario debe tener entre 3 y 100 caracteres.", true); return; }
        if (!ValidatePassword(password, NewUserConfirmBox.Password)) return;
        var currentPassword = ReadCurrentPassword();
        if (currentPassword is null) return;
        CurrentPasswordBox.Clear();
        NewUserPasswordBox.Clear();
        NewUserConfirmBox.Clear();
        await RunAsync(async () =>
        {
            using var response = await _user.CreateAsync(username, password, currentPassword);
            ShowResponse(response, "Usuario creado correctamente.");
            if (response.IsSuccessStatusCode) NewUsernameTextBox.Clear();
        }, refresh: true);
    }

    private async void ToggleStatusButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || UsersDataGrid.SelectedItem is not UserDto selected) return;
        if (selected.IsActive && string.Equals(selected.UserName, _username, StringComparison.OrdinalIgnoreCase))
        { ShowStatus("No puedes desactivar tu propio usuario.", true); return; }
        var currentPassword = ReadCurrentPassword();
        if (currentPassword is null) return;
        var activate = !selected.IsActive;
        var action = activate ? "activar" : "desactivar";
        if (MessageBox.Show($"¿Deseas {action} a {selected.UserName}?", "Cambiar estado", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        CurrentPasswordBox.Clear();
        await RunAsync(async () =>
        {
            using var response = await _user.ChangeStatusAsync(selected.Id, activate, currentPassword);
            ShowResponse(response, "Estado actualizado correctamente.");
        }, refresh: true);
    }

    private async void ChangePasswordButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var password = NewPasswordBox.Password;
        if (!ValidatePassword(password, ConfirmPasswordBox.Password)) return;
        var currentPassword = ReadCurrentPassword();
        if (currentPassword is null) return;
        CurrentPasswordBox.Clear();
        NewPasswordBox.Clear();
        ConfirmPasswordBox.Clear();
        await RunAsync(async () =>
        {
            using var response = await _user.ChangePasswordAsync(currentPassword, password);
            ShowResponse(response, "Contraseña actualizada correctamente.");
        });
    }
}
