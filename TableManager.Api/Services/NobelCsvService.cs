using System.Globalization;
using System.Reflection;
using System.Text;
using Microsoft.VisualBasic.FileIO;
using TableManager.Modelo;

namespace TableManager.Api.Services;

public class NobelCsvService
{
    private static readonly PropertyInfo[] Properties = typeof(NobelDto)
        .GetProperties()
        .Where(p => p.CanWrite && p.Name != nameof(NobelDto.Id))
        .ToArray();

    private static readonly Dictionary<string, PropertyInfo> Headers = Properties.ToDictionary(p => Normalize(p.Name));

    private readonly NullabilityInfoContext _nullability = new();

    public List<NobelDto> Read(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        using var parser = new TextFieldParser(reader);

        parser.SetDelimiters(",");
        parser.HasFieldsEnclosedInQuotes = true;

        var headers = parser.ReadFields()?.Select(Normalize).ToArray();

        var errorHeader = false;

        if (headers is null)
            throw new InvalidDataException("Cabeceras vacías o con errores");

        errorHeader = headers.Length != Headers.Count || errorHeader;
        errorHeader = headers.Distinct().Count() != headers.Length || errorHeader;
        errorHeader = headers.Any(h => !Headers.ContainsKey(h)) || errorHeader;
        if (errorHeader)
            throw new InvalidDataException("Cabeceras incorrectas");

        var columns = headers.Select(h => Headers[h]).ToArray();
        var nobels = new List<NobelDto>();

        var uniqueKeys = new HashSet<(int Year, string Category, int LaureateId)>();

        while (!parser.EndOfData)
        {
            var line = parser.LineNumber;
            try
            {
                var fields = parser.ReadFields();

                if (fields is null)
                    throw new InvalidDataException("Fila vacía o nula");
                if (fields.Length != columns.Length)
                    throw new InvalidDataException(
                        "La fila no contiene todos los campos requeridos");

                var nobel = ParseRow(fields, columns);
                ValidateNobel(nobel);

                var key = nobel.GetImportKey();
                if (!uniqueKeys.Add(key))
                    throw new InvalidDataException("Registro duplicado");

                nobels.Add(nobel);
            }
            catch (Exception e) when (
                e is FormatException
                    or OverflowException
                    or InvalidDataException
                    or MalformedLineException)
            {
                throw new InvalidDataException(
                    $"Error en la línea {line}: {e.Message}", e);
            }
        }

        if (nobels.Count == 0)
            throw new InvalidDataException("El CSV está vacío");

        return nobels;
    }

    private static void ValidateNobel(NobelDto nobel)
    {
        if (nobel.Year < 1901)
            throw new InvalidDataException("Año incorrecto");
        if (nobel.LaureateId <= 0)
            throw new InvalidDataException("LaureateId incorrecto");
        if (nobel.BirthDate > nobel.DeathDate)
            throw new InvalidDataException("La f.nacimiento es posterior a la de fallecimiento");
    }

    private NobelDto ParseRow(string[] fields, PropertyInfo[] columns)
    {
        var nobel = new NobelDto();
        for (var i = 0; i < columns.Length; i++)
        {
            var property = columns[i];
            var value = ConvertValue(fields[i], property);
            property.SetValue(nobel, value);
        }

        return nobel;
    }
    
    private object? ConvertValue(string value, PropertyInfo property)
    {
        var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;

        if (string.IsNullOrWhiteSpace(value) || value.Equals("NA", StringComparison.OrdinalIgnoreCase))
        {
            if (_nullability.Create(property).WriteState == NullabilityState.Nullable)
                return null;

            throw new InvalidDataException($"El campo {property.Name} es obligatorio");
        }

        if (type == typeof(DateTime))
            return DateTime.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        return Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
    }

    private static string Normalize(string name)
    {
        return name
            .Replace(" ", "")
            .Replace("_", "")
            .Trim().ToLowerInvariant();
    }

}