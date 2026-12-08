using System.Collections.ObjectModel;
using System.Data;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TableManager.ApiClient.Services;
using TableManager.Modelo;

namespace TableManager.WPF.Views;

/// <summary>Vista de chat preparada para recibir resultados tabulares de la API.</summary>
public partial class AssistantView : UserControl
{
    // La función se proporcionará cuando exista el endpoint del asistente en la API.
    private readonly HttpChatService _chat;
    private readonly ObservableCollection<ChatMessage> _messages = new();
    private bool _busy;

    public AssistantView(HttpChatService chat)
    {
        _chat = chat;
        InitializeComponent();
        MessagesControl.ItemsSource = _messages;
        AddMessage(new ChatMessage("Asistente IA", "Formula una consulta sobre los premios Nobel. Los resultados aparecerán en una tabla."));
        StatusTextBlock.Text = "Asistente disponible.";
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
        SendButton.IsEnabled = !_busy && !string.IsNullOrWhiteSpace(PromptTextBox.Text);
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
        if (_busy || string.IsNullOrWhiteSpace(prompt)) return;
        
        _busy = true;
        RefreshSendButton();
        PromptTextBox.IsEnabled = false;
        PromptTextBox.Clear();
        
        AddMessage(new ChatMessage("Tú", prompt, IsUser: true));
        StatusTextBlock.Text = "Consultando...";
        
        try
        {
            var response = await _chat.SendMessageAsync(prompt);
            var table = CreateResultTable(response.Rows);
            
            AddMessage(new ChatMessage("Asistente IA", response.Message, table?.DefaultView));
            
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
            PromptTextBox.Focus();
        }
    }
    
    private static DataTable? CreateResultTable(JsonElement? rows)
    {
        if (rows is null) return null;

        var items = rows.Value.Deserialize<List<NobelDto>>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (items is null || items.Count == 0) return null;

        // Por legibilidad dejamos solo las cinco columnas principales
        var table = new DataTable();
        table.Columns.Add("ID", typeof(int));
        table.Columns.Add("Año", typeof(int));
        table.Columns.Add("Galardonado");
        table.Columns.Add("Categoría");
        table.Columns.Add("País");

        foreach (var item in items)
        {
            table.Rows.Add(
                item.Id,
                item.Year,
                item.FullName,
                item.Category,
                item.BirthCountry ?? "-");
        }

        return table;
    }
}
