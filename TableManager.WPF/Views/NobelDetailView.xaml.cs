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
    }

    // Cargar los catálogos y los valores del registro.
    private void LoadForm()
    {
        CategoryComboBox.ItemsSource = NobelCatalog
            .WithCurrent(NobelCatalog.Categories, _original?.Category)
            .ToList();

        LaureateTypeComboBox.ItemsSource = NobelCatalog
            .WithCurrent(NobelCatalog.LaureateTypes, _original?.LaureateType)
            .ToList();

        SexComboBox.ItemsSource = NobelCatalog
            .WithCurrent(NobelCatalog.Sexes, _original?.Sex)
            .Prepend(new NobelCatalog.Option("Sin especificar", ""))
            .ToList();

        BirthCountryComboBox.ItemsSource = CountryCatalog.Options;
        OrganizationCountryComboBox.ItemsSource = CountryCatalog.Options;
        DeathCountryComboBox.ItemsSource = CountryCatalog.Options;

        SexComboBox.SelectedIndex = 0;

        if (_original is null)
        {
            TitleTextBlock.Text = "Nuevo premio Nobel";
            RecordIdTextBlock.Text = "El ID interno será asignado por el servidor";
            return;
        }

        TitleTextBlock.Text = "Editar premio Nobel";
        RecordIdTextBlock.Text = $"ID del registro: {_original.Id}";

        YearTextBox.Text = _original.Year.ToString();
        CategoryComboBox.SelectedValue = _original.Category;
        PrizeTextBox.Text = _original.Prize;
        PrizeShareTextBox.Text = _original.PrizeShare;
        MotivationTextBox.Text = _original.Motivation ?? "";

        FullNameTextBox.Text = _original.FullName;
        LaureateIdTextBox.Text = _original.LaureateId.ToString();
        LaureateTypeComboBox.SelectedValue = _original.LaureateType;
        SexComboBox.SelectedValue = _original.Sex ?? "";

        BirthDateTextBox.Text = FormatDate(_original.BirthDate);
        BirthCityTextBox.Text = _original.BirthCity ?? "";
        BirthCountryComboBox.Text = _original.BirthCountry ?? "";

        OrganizationNameTextBox.Text = _original.OrganizationName ?? "";
        OrganizationCityTextBox.Text = _original.OrganizationCity ?? "";
        OrganizationCountryComboBox.Text = _original.OrganizationCountry ?? "";

        DeathDateTextBox.Text = FormatDate(_original.DeathDate);
        DeathCityTextBox.Text = _original.DeathCity ?? "";
        DeathCountryComboBox.Text = _original.DeathCountry ?? "";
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
        var validLaureateId = int.TryParse(LaureateIdTextBox.Text, out var laureateId);

        var category = CategoryComboBox.SelectedValue as string;
        var laureateType = LaureateTypeComboBox.SelectedValue as string;

        var validBirthDate = TryReadDate(BirthDateTextBox.Text, out var birthDate);
        var validDeathDate = TryReadDate(DeathDateTextBox.Text, out var deathDate);

        if (!validYear || yearText.Length != 4 || year < 1901)
            errorText = "Introduce un año válido con formato AAAA";
        else if (string.IsNullOrWhiteSpace(category))
            errorText = "Selecciona una categoría";
        else if (string.IsNullOrWhiteSpace(PrizeTextBox.Text))
            errorText = "Introduce el nombre del premio";
        else if (string.IsNullOrWhiteSpace(PrizeShareTextBox.Text))
            errorText = "Introduce la participación en el premio";
        else if (string.IsNullOrWhiteSpace(FullNameTextBox.Text))
            errorText = "Introduce el nombre del galardonado";
        else if (!validLaureateId || laureateId <= 0)
            errorText = "Introduce un ID de galardonado válido";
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
}