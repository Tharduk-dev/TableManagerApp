using System.Collections.ObjectModel;
using System.Data;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace TableManager.WPF.Views;

/// <summary>Vista de chat preparada para recibir resultados tabulares de la API.</summary>
public partial class AssistantView : UserControl
{
    // La función se proporcionará cuando exista el endpoint del asistente en la API.
    private readonly Func<string, Task<DataTable>>? _queryAsync;
    private readonly ObservableCollection<ChatMessage> _messages = new();
    private bool _busy;

    public AssistantView(Func<string, Task<DataTable>>? queryAsync = null)
    {
        _queryAsync = queryAsync;
        InitializeComponent();
        MessagesControl.ItemsSource = _messages;
        AddMessage(new ChatMessage("Asistente IA", "Formula una consulta sobre los premios Nobel. Los resultados aparecerán en una tabla."));
        StatusTextBlock.Text = _queryAsync is null ? "Pendiente de conexión con la API del asistente." : "Asistente disponible.";
        RefreshSendButton();
    }

    // DataView permite que WPF genere las columnas sin conocer el esquema del resultado.
    public sealed record ChatMessage(string Sender, string Text, DataView? Result = null, bool IsUser = false);

    private void AddMessage(ChatMessage message)
    {
        _messages.Add(message);
        ChatScrollViewer.UpdateLayout();
        ChatScrollViewer.ScrollToEnd();
    }

    private void RefreshSendButton()
    {
        if (SendButton is null || PromptTextBox is null) return;
        SendButton.IsEnabled = !_busy && _queryAsync is not null && !string.IsNullOrWhiteSpace(PromptTextBox.Text);
    }

    private void PromptTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        RefreshSendButton();
    }

    private async void PromptTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        await SendAsync();
    }

    private async void SendButton_Click(object sender, RoutedEventArgs e)
    {
        await SendAsync();
    }

    private async Task SendAsync()
    {
        var prompt = PromptTextBox.Text.Trim();
        if (_busy || _queryAsync is null || string.IsNullOrWhiteSpace(prompt)) return;
        _busy = true;
        RefreshSendButton();
        PromptTextBox.IsEnabled = false;
        PromptTextBox.Clear();
        AddMessage(new ChatMessage("Tú", prompt, IsUser: true));
        StatusTextBlock.Text = "Consultando...";
        try
        {
            var result = await _queryAsync(prompt);
            AddMessage(new ChatMessage("Asistente IA", $"{result.Rows.Count} registros", result.DefaultView));
            StatusTextBlock.Text = "Consulta completada.";
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            AddMessage(new ChatMessage("Asistente IA", "Sesión caducada. Vuelve a iniciar sesión."));
            StatusTextBlock.Text = "Consulta no completada.";
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            AddMessage(new ChatMessage("Asistente IA", "No se ha podido completar la consulta."));
            StatusTextBlock.Text = "Error de consulta.";
        }
        finally
        {
            _busy = false;
            PromptTextBox.IsEnabled = true;
            RefreshSendButton();
        }
    }
}
