using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;

using TableManager.Modelo;
using TableManager.WPF.Models;
using TableManager.ApiClient.Services;

namespace TableManager.WPF.Views;

/// <summary>
/// Formulario compartido para crear y editar registros Nobel.
/// </summary>
public partial class NobelDetailView : UserControl
{
    private readonly HttpNobelService _nobel;
    private readonly NobelDto? _original;
    private bool _isSaving;
    private bool _refreshOnReturn;

    // Notificar al contenedor que debe recuperar el Master.
    // El booleano indica si debe actualizar el listado.
    public event Action<bool>? Finished;

    public NobelDetailView(HttpNobelService nobel, NobelDto? original = null)
    {
        InitializeComponent();

        _nobel = nobel;
        _original = original;

        LoadForm();

        if (_original is null)
            Loaded += NobelDetailView_Loaded;
    }

    // Cargar los catálogos y los datos del premio.
    private void LoadForm()
    {
        CategoryComboBox.ItemsSource = NobelCatalog.WithCurrent(NobelCatalog.Categories, _original?.Category).ToList();

        BirthCountryComboBox.ItemsSource = CountryCatalog.Options;
        OrganizationCountryComboBox.ItemsSource = CountryCatalog.Options;
        DeathCountryComboBox.ItemsSource = CountryCatalog.Options;

        LoadLaureate(_original);

        if (_original is null)
        {
            TitleTextBlock.Text = "Nuevo premio Nobel";
            RecordIdTextBlock.Text = "El ID interno será asignado por el servidor";
            LaureateSelectorPanel.Visibility = Visibility.Visible;
            return;
        }

        TitleTextBlock.Text = "Editar premio Nobel";
        RecordIdTextBlock.Text = $"ID del registro: {_original.Id}";

        YearTextBox.Text = _original.Year.ToString();
        CategoryComboBox.SelectedValue = _original.Category;
        PrizeTextBox.Text = _original.Prize;
        PrizeShareTextBox.Text = _original.PrizeShare;
        MotivationTextBox.Text = _original.Motivation ?? "";

        OrganizationNameTextBox.Text = _original.OrganizationName ?? "";
        OrganizationCityTextBox.Text = _original.OrganizationCity ?? "";
        OrganizationCountryComboBox.Text = _original.OrganizationCountry ?? "";
    }
    
    // Cargar o limpiar los datos personales del galardonado.
    private void LoadLaureate(NobelDto? laureate)
    {
        LaureateTypeComboBox.ItemsSource = NobelCatalog
            .WithCurrent(NobelCatalog.LaureateTypes, laureate?.LaureateType)
            .ToList();

        SexComboBox.ItemsSource = NobelCatalog
            .WithCurrent(NobelCatalog.Sexes, laureate?.Sex)
            .Prepend(new NobelCatalog.Option("Sin especificar", ""))
            .ToList();

        LaureateIdTextBox.Text = laureate?.LaureateId.ToString() ?? "Automático";
        FullNameTextBox.Text = laureate?.FullName ?? "";

        LaureateTypeComboBox.SelectedValue = laureate?.LaureateType;
        SexComboBox.SelectedValue = laureate?.Sex ?? "";

        BirthDateTextBox.Text = FormatDate(laureate?.BirthDate);
        BirthCityTextBox.Text = laureate?.BirthCity ?? "";
        BirthCountryComboBox.Text = laureate?.BirthCountry ?? "";

        DeathDateTextBox.Text = FormatDate(laureate?.DeathDate);
        DeathCityTextBox.Text = laureate?.DeathCity ?? "";
        DeathCountryComboBox.Text = laureate?.DeathCountry ?? "";
    }
    
    // Recuperar los galardonados disponibles al crear un registro.
    private async void NobelDetailView_Loaded(object sender, RoutedEventArgs e)
    {
        Loaded -= NobelDetailView_Loaded;
        SetBusy(true);
        SaveButton.Content = "Cargando...";
        var loaded = false;

        try
        {
            var laureates = await _nobel.GetLaureatesAsync();
            LaureateComboBox.ItemsSource = laureates
                .Select(n => new { Label = $"{n.FullName} (ID: {n.LaureateId})", Nobel = n })
                .Prepend(new { Label = "Nuevo galardonado", Nobel = new NobelDto() })
                .ToList();

            LaureateComboBox.SelectedIndex = 0;
            loaded = true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            StatusTextBlock.Text = "No se han podido recuperar los galardonados.";
        }
        finally
        {
            SetBusy(false);
            SaveButton.IsEnabled = loaded;
        }
    }

    // Representar las fechas con el mismo formato utilizado en el CSV.
    private static string FormatDate(DateTime? date)
    {
        return date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
    }

    // Los campos opcionales vacíos se envían como null.
    private static string? OptionalText(string? text)
    {
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    // Conservar los nombres históricos de países si no se modifican.
    private static string? ReadCountry(ComboBox comboBox, string? original)
    {
        var text = comboBox.Text.Trim();

        return text == original
            ? original
            : CountryCatalog.GetSearchValue(text);
    }

    // Validar una fecha opcional con formato AAAA-MM-DD.
    private static bool TryReadDate(string text, out DateTime? value)
    {
        value = null;

        if (string.IsNullOrWhiteSpace(text)) return true;

        if (!DateTime.TryParseExact(
                text.Trim(),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var date))
            return false;

        value = date;
        return true;
    }

    // Validar los campos y construir un objeto independiente.
    private NobelDto? ReadForm()
    {
        var errorText = string.Empty;

        var yearText = YearTextBox.Text.Trim();
        var validYear = int.TryParse(yearText, out var year);
        var laureateId = _original?.LaureateId ?? (LaureateComboBox.SelectedValue as NobelDto)?.LaureateId ?? 0;

        var category = CategoryComboBox.SelectedValue as string;
        var laureateType = LaureateTypeComboBox.SelectedValue as string;

        var validBirthDate = TryReadDate(BirthDateTextBox.Text, out var birthDate);
        var validDeathDate = TryReadDate(DeathDateTextBox.Text, out var deathDate);

        if (_original is null && LaureateComboBox.SelectedValue is not NobelDto)
            errorText = "Selecciona un galardonado";
        else if (!validYear || yearText.Length != 4 || year < 1901)
            errorText = "Introduce un año válido con formato AAAA";
        else if (string.IsNullOrWhiteSpace(category))
            errorText = "Selecciona una categoría";
        else if (string.IsNullOrWhiteSpace(PrizeTextBox.Text))
            errorText = "Introduce el nombre del premio";
        else if (string.IsNullOrWhiteSpace(PrizeShareTextBox.Text))
            errorText = "Introduce la participación en el premio";
        else if (string.IsNullOrWhiteSpace(FullNameTextBox.Text))
            errorText = "Introduce el nombre del galardonado";
        else if (string.IsNullOrWhiteSpace(laureateType))
            errorText = "Selecciona el tipo de galardonado";
        else if (!validBirthDate)
            errorText = "Fecha de nacimiento incorrecta. Utiliza AAAA-MM-DD";
        else if (!validDeathDate)
            errorText = "Fecha de fallecimiento incorrecta. Utiliza AAAA-MM-DD";
        else if (birthDate > deathDate)
            errorText = "El fallecimiento no puede ser anterior al nacimiento";

        if (!string.IsNullOrEmpty(errorText))
        {
            StatusTextBlock.Text = errorText;
            return null;
        }

        return new NobelDto
        {
            Id = _original?.Id ?? 0,

            Year = year,
            Category = category!,
            Prize = PrizeTextBox.Text.Trim(),
            PrizeShare = PrizeShareTextBox.Text.Trim(),
            Motivation = OptionalText(MotivationTextBox.Text),

            FullName = FullNameTextBox.Text.Trim(),
            LaureateId = laureateId,
            LaureateType = laureateType!,
            Sex = OptionalText(SexComboBox.SelectedValue as string),

            BirthDate = birthDate,
            BirthCity = OptionalText(BirthCityTextBox.Text),
            BirthCountry = ReadCountry(BirthCountryComboBox, _original?.BirthCountry),

            OrganizationName = OptionalText(OrganizationNameTextBox.Text),
            OrganizationCity = OptionalText(OrganizationCityTextBox.Text),
            OrganizationCountry = ReadCountry(OrganizationCountryComboBox, _original?.OrganizationCountry),

            DeathDate = deathDate,
            DeathCity = OptionalText(DeathCityTextBox.Text),
            DeathCountry = ReadCountry(DeathCountryComboBox, _original?.DeathCountry)
        };
    }

    // Bloquear el formulario durante el envío.
    private void SetBusy(bool busy)
    {
        _isSaving = busy;

        FormPanel.IsEnabled = !busy;
        SaveButton.IsEnabled = !busy;
        CancelButton.IsEnabled = !busy;

        SaveButton.Content = busy
            ? "Guardando..."
            : "Guardar registro";
    }

    // Crear o modificar dependiendo del registro recibido.
    private async void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isSaving) return;

        StatusTextBlock.Text = string.Empty;

        var dto = ReadForm();
        if (dto is null) return;

        SetBusy(true);

        try
        {
            bool success;
            HttpStatusCode statusCode;

            if (_original is null)
            {
                var response = await _nobel.CreateAsync(dto);

                success = response.Success;
                statusCode = response.HttpStatusCode;
            }
            else
            {
                using var response = await _nobel.UpdateAsync(dto.Id, dto);

                success = response.IsSuccessStatusCode;
                statusCode = response.StatusCode;
            }

            if (!success)
            {
                StatusTextBlock.Text = statusCode switch
                {
                    HttpStatusCode.Unauthorized => "Sesión caducada. Vuelve a iniciar sesión.",
                    HttpStatusCode.NotFound => "El registro ya no existe.",
                    HttpStatusCode.BadRequest => "Los datos enviados no son válidos.",
                    _ => $"Error al guardar: {statusCode}"
                };

                _refreshOnReturn = true;
                return;
            }
        }
        catch (HttpRequestException)
        {
            _refreshOnReturn = true;
            StatusTextBlock.Text = "Error de comunicación. Comprueba el listado antes de volver a guardar.";
            return;
        }
        catch (TaskCanceledException)
        {
            _refreshOnReturn = true;
            StatusTextBlock.Text = "No se ha podido confirmar el guardado. Comprueba el listado antes de repetirlo.";
            return;
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            _refreshOnReturn = true;
            StatusTextBlock.Text = "Error inesperado al guardar el registro.";
            return;
        }
        finally
        {
            SetBusy(false);
        }

        Finished?.Invoke(true);
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isSaving) return;

        Finished?.Invoke(_refreshOnReturn);
    }
    
    private void LaureateComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_original is not null) return;
        if (LaureateComboBox.SelectedValue is not NobelDto selected) return;

        var isNew = selected.LaureateId == 0;
        LoadLaureate(isNew ? null : selected);

        LaureateFields.IsEnabled = isNew;
        DeathFields.IsEnabled = isNew;
    }
}