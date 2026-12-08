using System.Net;
using System.Net.Http;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

using TableManager.Modelo;
using TableManager.WPF.Models;
using TableManager.Contracts.DTOs;
using TableManager.ApiClient.Services;

namespace TableManager.WPF.Views;

/// <summary>
/// Vista Master para consultar y gestionar los registros Nobel
/// </summary>
public partial class NobelListView : UserControl
{
    private readonly HttpNobelService _nobel;
    
    private NobelQuery _query = new();
    private PagedResult<NobelDto>? _result;
    
    private bool _isLoading;

    public event Action<NobelDto?>? DetailRequested;

    public NobelListView(HttpNobelService nobel)
    {
        InitializeComponent();
        _nobel = nobel;
        CountryComboBox.ItemsSource = CountryCatalog.Options;
        CategoryComboBox.ItemsSource = NobelCatalog.Categories
            .Prepend(new NobelCatalog.Option("Todas las categorías", ""))
            .ToList();

        SexComboBox.ItemsSource = NobelCatalog.Sexes
            .Prepend(new NobelCatalog.Option("Todos", ""))
            .ToList();

        CategoryComboBox.SelectedIndex = 0;
        SexComboBox.SelectedIndex = 0;
    }

    // Cargar la primera página al mostrar la vista
    private async void NobelListView_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= NobelListView_Loaded;
        await LoadPageAsync(_query);
    }

    // Consultar una página de registros
    private async Task LoadPageAsync(NobelQuery query)
    {
        if (_isLoading) return;
        SetBusy(true);

        StatusTextBlock.Text = string.Empty;
        TotalTextBlock.Text = "Cargando registros...";

        try
        {
            var result = await _nobel.GetAllAsync(query);
            
            // Ajustar la página si ha desaparecido después de una modificación
            var lastPage = Math.Max(1, result.TotalPages);

            if (query.Page > lastPage)
            {
                query.Page = lastPage;
                result = await _nobel.GetAllAsync(query);
            }

            // Actualizar la consulta únicamente si ha tenido éxito.
            _query = query;
            _result = result;

            // WPF genera las filas mediante Binding.
            NobelDataGrid.ItemsSource = result.Items;

            TotalTextBlock.Text = $"{result.TotalCount} registros";

            PageTextBlock.Text = result.TotalCount == 0 ? "0 / 0" : $"{result.Page} / {result.TotalPages}";
        }
        catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.Unauthorized)
        {
            StatusTextBlock.Text = "Sesión caducada. Vuelve a iniciar sesión.";
        }
        catch (HttpRequestException)
        {
            StatusTextBlock.Text = "No se han podido consultar los registros.";
        }
        catch (TaskCanceledException)
        {
            StatusTextBlock.Text = "El servidor ha tardado demasiado en responder.";
        }
        catch (Exception e)
        {
            Debug.WriteLine(e);

            StatusTextBlock.Text = "Error inesperado al cargar los registros.";
        }
        finally
        {
            SetBusy(false);
            TotalTextBlock.Text = _result is null ? "Sin resultados cargados" : $"{_result.TotalCount} registros";
        }
    }

    // Aplicar los filtros introducidos por el usuario
    private async void SearchButton_Click(object sender, RoutedEventArgs e)
    {
        StatusTextBlock.Text = string.Empty;
        var errorText = string.Empty;

        int? year = null;
        var yearText = YearTextBox.Text.Trim();
        if (!string.IsNullOrEmpty(yearText))
        {
            if (yearText.Length != 4) errorText = "Solo se admiten 4 valores numéricos";
            else if (!int.TryParse(yearText, out var value)) errorText = "Solo se admiten números";
            else if (value < 1901) errorText = "El año debe ser superior a 1901";
            else year = value;

            if (!string.IsNullOrEmpty(errorText))
            {
                StatusTextBlock.Text = errorText;
                return;
            }
        }

        var pageSize = int.Parse(((ComboBoxItem)PageSizeComboBox.SelectedItem).Content.ToString()!);

        var query = new NobelQuery
        {
            Name = NameTextBox.Text.Trim(),
            Country = CountryCatalog.GetSearchValue(CountryComboBox.Text),
            Year = year,
            Category = CategoryComboBox.SelectedValue as string,
            Sex = SexComboBox.SelectedValue as string,
            PageSize = pageSize,
            Page = 1
        };

        await LoadPageAsync(query);
    }
    
    // Recuperar la consulta inicial
    private async void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        NameTextBox.Clear();
        YearTextBox.Clear();

        CountryComboBox.SelectedIndex = -1;
        CountryComboBox.Text = string.Empty;

        CategoryComboBox.SelectedIndex = 0;
        SexComboBox.SelectedIndex = 0;
        PageSizeComboBox.SelectedIndex = 0;

        await LoadPageAsync(new NobelQuery());
    }

    // Cambiar de página conservando los filtros aplicados
    private Task GoToPageAsync(int page)
    {
        var query = new NobelQuery
        {
            Name = _query.Name,
            Country = _query.Country,
            Year = _query.Year,
            Category = _query.Category,
            Sex = _query.Sex,
            PageSize = _query.PageSize,
            Page = page
        };

        return LoadPageAsync(query);
    }
    
    // Actualizar los resultados conservando los filtros y la página.
    public Task RefreshAsync()
    {
        return GoToPageAsync(_query.Page);
    }

    private async void PreviousButton_Click(object sender, RoutedEventArgs e)
    {
        if (_result?.HasPrevious == true) await GoToPageAsync(_result.Page - 1);
    }

    private async void NextButton_Click(object sender, RoutedEventArgs e)
    {
        if (_result?.HasNext == true) await GoToPageAsync(_result.Page + 1);
    }
    
    private void NewButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isLoading) return;
        DetailRequested?.Invoke(null);
    }
    
    private async void EditButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isLoading) return;
        if (NobelDataGrid.SelectedItem is not NobelDto selected) return;

        SetBusy(true);
        StatusTextBlock.Text = string.Empty;

        NobelDto? nobel = null;

        try
        {
            nobel = await _nobel.GetByIdAsync(selected.Id);

            if (nobel is null)
                StatusTextBlock.Text = "El registro ya no existe. Actualiza el listado.";
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            StatusTextBlock.Text = "Sesión caducada. Vuelve a iniciar sesión.";
        }
        catch (HttpRequestException)
        {
            StatusTextBlock.Text = "No se ha podido recuperar el registro.";
        }
        catch (TaskCanceledException)
        {
            StatusTextBlock.Text = "El servidor ha tardado demasiado en responder.";
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            StatusTextBlock.Text = "Error inesperado al recuperar el registro.";
        }
        finally
        {
            SetBusy(false);
        }

        if (nobel is not null && IsLoaded)
            DetailRequested?.Invoke(nobel);
    }
    
    // Eliminar el registro seleccionado previa confirmación
    private async void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isLoading) return;
        if (NobelDataGrid.SelectedItem is not NobelDto nobel) return;

        var confirmation = MessageBox.Show(
            Window.GetWindow(this)!,
            $"¿Deseas eliminar el siguiente registro?\n\n{nobel.FullName}\n{nobel.Year} - {nobel.Category}",
            "Confirmar eliminación",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        if (confirmation != MessageBoxResult.Yes) return;

        SetBusy(true);
        StatusTextBlock.Text = string.Empty;

        try
        {
            using var response = await _nobel.DeleteAsync(nobel.Id);
            if (!response.IsSuccessStatusCode)
            {
                StatusTextBlock.Text = response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized => "Sesión caducada. Vuelve a iniciar sesión.",
                    HttpStatusCode.NotFound => "El registro ya no existe. Actualiza el listado.",
                    _ => $"Error al eliminar: {response.StatusCode}"
                };

                return;
            }

            NobelDataGrid.SelectedItem = null;
        }
        catch (HttpRequestException)
        {
            StatusTextBlock.Text = "Error de comunicación. Actualiza el listado.";
            return;
        }
        catch (TaskCanceledException)
        {
            StatusTextBlock.Text = "No se ha podido confirmar la eliminación. Actualiza el listado.";
            return;
        }
        finally
        {
            SetBusy(false);
        }

        // Recargar el listado conservando los filtros y la página
        await GoToPageAsync(_query.Page);
    }
    
    // Actualizar las acciones disponibles según la selección
    private void RefreshActionButtons()
    {
        var hasSelection = NobelDataGrid.SelectedItem is NobelDto;
        
        NewButton.IsEnabled = !_isLoading;
        EditButton.IsEnabled = !_isLoading && hasSelection;
        DeleteButton.IsEnabled = !_isLoading && hasSelection;
    }

    private void NobelDataGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RefreshActionButtons();
    }
    
    // Bloquear los controles mientras se ejecuta una petición
    private void SetBusy(bool busy)
    {
        _isLoading = busy;

        FilterPanel.IsEnabled = !busy;
        NobelDataGrid.IsEnabled = !busy;
        ActionPanel.IsEnabled = !busy;

        PreviousButton.IsEnabled = !busy && _result?.HasPrevious == true;
        NextButton.IsEnabled = !busy && _result?.HasNext == true;

        RefreshActionButtons();
    }
}