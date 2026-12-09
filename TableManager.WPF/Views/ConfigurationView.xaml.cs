using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using TableManager.ApiClient.Services;
using TableManager.Contracts.DTOs;
using TableManager.Contracts.Enums;

namespace TableManager.WPF.Views;

/// <summary>Configuración del modo de acceso y gestión del CSV.</summary>
public partial class ConfigurationView : UserControl
{
    private readonly HttpNobelService _nobel;
    private readonly HttpPersistenceService _persistence;
    private readonly HttpChatService _chat;
    private PersistenceMode? _mode;
    private ChatRoutingMode? _routingMode;
    private bool _hasChanges;
    private bool _busy;
    private string? _filePath;
    private byte[]? _validatedFile;

    public event Action<PersistenceMode?>? ModeChanged;

    public ConfigurationView(HttpNobelService nobel, HttpPersistenceService persistence, HttpChatService chat)
    {
        InitializeComponent();
        _nobel = nobel;
        _persistence = persistence;
        _chat = chat;
    }

    private async void ConfigurationView_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= ConfigurationView_Loaded;
        await RunAsync(async () => { await RefreshStateAsync(); ShowStatus("Estado actualizado."); });
    }

    // Leer el estado efectivo del servidor, no el appsettings del cliente.
    private async Task RefreshStateAsync()
    {
        _mode = null;
        _hasChanges = false;
        _routingMode = null;
        RoutingModeTextBlock.Text = "Consultando...";
        ActiveModeTextBlock.Text = "Consultando...";
        ChangesTextBlock.Text = "Consultando...";
        try
        {
            _mode = await _persistence.GetModeAsync();
            ModeComboBox.SelectedValue = _mode.Value.ToString();
            ActiveModeTextBlock.Text = _mode == PersistenceMode.Connected
                ? "Modo activo: Conectado" : "Modo activo: Desconectado";
            _hasChanges = _mode == PersistenceMode.Disconnected && await _persistence.HasChangesAsync();
            ChangesTextBlock.Text = _mode == PersistenceMode.Connected
                ? "Los cambios se guardan directamente en MariaDB."
                : _hasChanges ? "Existen cambios pendientes de guardar." : "No hay cambios pendientes.";
        }
        catch
        {
            if (_mode is null) ActiveModeTextBlock.Text = "Modo activo: Desconocido";
            ChangesTextBlock.Text = "No se ha podido comprobar si hay cambios pendientes.";
            throw;
        }
        finally
        {
            ModeChanged?.Invoke(_mode);
        }

        try
        {
            _routingMode = await _chat.GetRoutingModeAsync();
            RoutingComboBox.SelectedValue = _routingMode.Value.ToString();
            RoutingModeTextBlock.Text = _routingMode == ChatRoutingMode.Hybrid
                ? "Modo activo: Híbrido (reglas + LLM)" : "Modo activo: Solo LLM";
        }
        catch
        {
            RoutingModeTextBlock.Text = "Modo activo: Desconocido";
            throw;
        }
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        ActionPanel.IsEnabled = !busy;
        ChangeModeButton.IsEnabled = !busy && _mode.HasValue;
        ChangeRoutingButton.IsEnabled = !busy && _routingMode.HasValue;
        SaveButton.IsEnabled = !busy && _mode == PersistenceMode.Disconnected && _hasChanges;
        UndoButton.IsEnabled = !busy && _mode == PersistenceMode.Disconnected;
        ValidateButton.IsEnabled = !busy && _filePath is not null;
        ImportButton.IsEnabled = !busy && _validatedFile is not null && _mode.HasValue;
    }

    private void ShowStatus(string message, bool error = false)
    {
        StatusTextBlock.Text = message;
        StatusTextBlock.Foreground = (Brush)FindResource(error ? "ErrorBrush" : "SuccessBrush");
    }

    // Serializar las peticiones de esta vista y recuperar el estado tras una modificación.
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
        { ShowStatus("Tiempo de espera agotado. Comprueba el estado antes de repetir la operación.", true); }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            ShowStatus("No se ha podido completar la operación. Comprueba el estado del servidor.", true);
        }
        finally
        {
            if (refresh)
            {
                try { await RefreshStateAsync(); }
                catch (Exception ex)
                {
                    Debug.WriteLine(ex);
                    ShowStatus(StatusTextBlock.Text + " No se ha podido actualizar el estado.", true);
                }
            }
            SetBusy(false);
        }
    }

    private async Task ShowErrorAsync(HttpResponseMessage response)
    {
        var message = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Sesión caducada. Vuelve a iniciar sesión.",
            HttpStatusCode.Forbidden => "Contraseña incorrecta o acceso denegado.",
            HttpStatusCode.Conflict => "No se puede deshacer la operación.",
            HttpStatusCode.BadRequest => await response.Content.ReadAsStringAsync(),
            _ => $"Error del servidor: {(int)response.StatusCode}. Comprueba el estado antes de repetir."
        };
        ShowStatus(string.IsNullOrWhiteSpace(message) ? "Petición incorrecta." : message, true);
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        await RunAsync(async () => { await RefreshStateAsync(); ShowStatus("Estado actualizado."); });
    }

    private async void ChangeModeButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || !Enum.TryParse<PersistenceMode>(ModeComboBox.SelectedValue as string, out var mode)) return;
        if (mode == _mode) { ShowStatus("Ese modo ya está activo."); return; }
        var password = ModePasswordBox.Password;
        if (string.IsNullOrWhiteSpace(password)) { ShowStatus("Introduce tu contraseña actual.", true); return; }
        var message = mode == PersistenceMode.Connected
            ? "¿Cambiar a conectado? Los cambios pendientes se guardarán en MariaDB."
            : "¿Cambiar a desconectado y cargar los datos en memoria?";
        if (MessageBox.Show(message, "Cambiar modo", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        ModePasswordBox.Clear();
        await RunAsync(async () =>
        {
            using var response = await _persistence.ChangeModeAsync(mode, password);
            if (response.IsSuccessStatusCode) ShowStatus("Modo actualizado correctamente.");
            else await ShowErrorAsync(response);
        }, refresh: true);
    }

    private async void ChangeRoutingButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || !Enum.TryParse<ChatRoutingMode>(RoutingComboBox.SelectedValue as string, out var mode)) return;
        if (mode == _routingMode) { ShowStatus("Ese enrutador ya está activo."); return; }
        var password = RoutingPasswordBox.Password;
        if (string.IsNullOrWhiteSpace(password)) { ShowStatus("Introduce tu contraseña actual.", true); return; }
        RoutingPasswordBox.Clear();
        await RunAsync(async () =>
        {
            using var response = await _chat.ChangeRoutingModeAsync(mode, password);
            if (response.IsSuccessStatusCode) ShowStatus("Enrutador actualizado correctamente.");
            else await ShowErrorAsync(response);
        }, refresh: true);
    }

    private async void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _mode != PersistenceMode.Disconnected || !_hasChanges) return;
        await RunAsync(async () =>
        {
            var saved = await _persistence.SaveAsync();
            ShowStatus(saved ? "Cambios guardados en MariaDB." : "No se ha podido confirmar el guardado.", !saved);
        }, refresh: true);
    }

    private async void UndoButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _mode != PersistenceMode.Disconnected) return;
        if (MessageBox.Show("¿Deshacer la última operación en memoria?", "Deshacer", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        await RunAsync(async () =>
        {
            using var response = await _persistence.UndoLastChangeAsync();
            if (response.IsSuccessStatusCode) ShowStatus("Última operación deshecha.");
            else await ShowErrorAsync(response);
        }, refresh: true);
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var dialog = new OpenFileDialog { Filter = "Ficheros CSV (*.csv)|*.csv", CheckFileExists = true };
        if (dialog.ShowDialog() != true) return;
        _filePath = dialog.FileName;
        _validatedFile = null;
        FileTextBox.Text = _filePath;
        CsvTextBlock.Text = "Pendiente de validación";
        StatusTextBlock.Text = string.Empty;
        SetBusy(false);
    }

    private async void ValidateButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _filePath is null) return;
        _validatedFile = null;
        CsvTextBlock.Text = "Pendiente de validación";
        await RunAsync(async () =>
        {
            var bytes = await File.ReadAllBytesAsync(_filePath);
            using var response = await _nobel.ValidateCsvAsync(bytes, Path.GetFileName(_filePath));
            if (!response.IsSuccessStatusCode) { await ShowErrorAsync(response); return; }
            var result = await response.Content.ReadFromJsonAsync<CsvResult>()
                ?? throw new InvalidDataException("Respuesta CSV incorrecta");
            _validatedFile = bytes;
            CsvTextBlock.Text = $"CSV válido: {result.Count} registros.";
            ShowStatus("Fichero validado correctamente.");
        });
    }

    private async void ImportButton_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || _validatedFile is null || _filePath is null || _mode is null) return;
        if (!Enum.TryParse<ImportMode>(ImportModeComboBox.SelectedValue as string, out var mode)) return;
        var password = ImportPasswordBox.Password;
        if (string.IsNullOrWhiteSpace(password)) { ShowStatus("Introduce tu contraseña actual.", true); return; }
        var message = mode == ImportMode.Replace
            ? "La importación sustituirá los registros existentes. ¿Continuar?"
            : "¿Añadir los registros que todavía no existen?";
        if (MessageBox.Show(message, "Importar CSV", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        ImportPasswordBox.Clear();
        await RunAsync(async () =>
        {
            using var response = await _nobel.ImportCsvAsync(_validatedFile, Path.GetFileName(_filePath), mode, password);
            if (!response.IsSuccessStatusCode) { await ShowErrorAsync(response); return; }
            var result = await response.Content.ReadFromJsonAsync<CsvResult>()
                ?? throw new InvalidDataException("Respuesta CSV incorrecta");
            ShowStatus($"Importación completada: {result.Count} registros incorporados.");
        }, refresh: true);
    }
}
