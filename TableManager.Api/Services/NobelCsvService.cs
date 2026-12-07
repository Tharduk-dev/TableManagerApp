using System.Globalization;
using System.Reflection;
using System.Text;
using Microsoft.VisualBasic.FileIO;
using TableManager.Modelo;

namespace TableManager.Api.Services;

/// <summary>
/// Lee y valida un CSV de premios Nobel antes de que el DAO modifique la persistencia
/// Usa reflexión para relacionar las cabeceras con las propiedades del modelo
/// </summary>
public class NobelCsvService
{
    // Obtener las propiedades que se pueden escribir, excepto el ID interno generado por la persistencia
    private static readonly PropertyInfo[] Properties = typeof(NobelDto)
        .GetProperties()
        .Where(p => p.CanWrite && p.Name != nameof(NobelDto.Id))
        .ToArray();

    // Relacionar los nombres normalizados de las columnas con las propiedades del modelo
    private static readonly Dictionary<string, PropertyInfo> Headers = Properties.ToDictionary(p => Normalize(p.Name));

    // Consultar si una propiedad admite null según sus anotaciones de nulabilidad
    private readonly NullabilityInfoContext _nullability = new();

    // Leer y validar el CSV completo; devolver los registros convertidos a NobelDto
    public List<NobelDto> Read(Stream stream)
    {
        // Leer el flujo en UTF-8 y mantenerlo abierto al liberar el lector
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        using var parser = new TextFieldParser(reader);

        // Usar coma como delimitador y permitir valores entrecomillados
        parser.SetDelimiters(",");
        parser.HasFieldsEnclosedInQuotes = true;

        // Normalizar las cabeceras del fichero para compararlas con las del modelo
        var headers = parser.ReadFields()?.Select(Normalize).ToArray();

        var errorHeader = false;

        if (headers is null)
            throw new InvalidDataException("Cabeceras vacías o con errores");

        // Exigir el número correcto de columnas, sin nombres repetidos ni desconocidos
        errorHeader = headers.Length != Headers.Count || errorHeader;
        errorHeader = headers.Distinct().Count() != headers.Length || errorHeader;
        errorHeader = headers.Any(h => !Headers.ContainsKey(h)) || errorHeader;
        if (errorHeader)
            throw new InvalidDataException("Cabeceras incorrectas");

        // Relacionar cada posición del CSV con su propiedad, aunque cambie el orden de las columnas
        var columns = headers.Select(h => Headers[h]).ToArray();
        var nobels = new List<NobelDto>();

        // Detectar duplicados dentro del mismo fichero mediante la clave de importación
        var uniqueKeys = new HashSet<(int Year, string Category, int LaureateId)>();

        // Leer cada fila y conservar su número para informar de posibles errores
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

                // Convertir y validar los valores de la fila antes de incorporarla a la lista
                var nobel = ParseRow(fields, columns);
                ValidateNobel(nobel);

                // Rechazar claves de importación repetidas en el CSV
                var key = nobel.GetImportKey();
                if (!uniqueKeys.Add(key))
                    throw new InvalidDataException("Registro duplicado");

                nobels.Add(nobel);
            }
            // Unificar los errores de lectura y conversión indicando la línea del CSV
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

        // Rechazar los ficheros que solo contienen cabeceras o no aportan registros
        if (nobels.Count == 0)
            throw new InvalidDataException("El CSV está vacío");

        return nobels;
    }

    // Comprobar las restricciones de dominio: año, identificador del galardonado y fechas
    private static void ValidateNobel(NobelDto nobel)
    {
        if (nobel.Year < 1901)
            throw new InvalidDataException("Año incorrecto");
        if (nobel.LaureateId <= 0)
            throw new InvalidDataException("LaureateId incorrecto");
        if (nobel.BirthDate > nobel.DeathDate)
            throw new InvalidDataException("La f.nacimiento es posterior a la de fallecimiento");
    }

    // Crear un objeto a partir de los valores de una fila usando reflection
    private NobelDto ParseRow(string[] fields, PropertyInfo[] columns)
    {
        var nobel = new NobelDto();
        for (var i = 0; i < columns.Length; i++)
        {
            var property = columns[i];
            var value = ConvertValue(fields[i], property);
            // Asignar el valor convertido a la propiedad correspondiente del modelo
            property.SetValue(nobel, value);
        }

        return nobel;
    }
    
    // Convertir el texto del CSV al tipo real de la propiedad, incluyendo tipos anulables
    private object? ConvertValue(string value, PropertyInfo property)
    {
        var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;

        // Interpretar valores vacíos o NA como null solo cuando la propiedad lo permite
        if (string.IsNullOrWhiteSpace(value) || value.Equals("NA", StringComparison.OrdinalIgnoreCase))
        {
            if (_nullability.Create(property).WriteState == NullabilityState.Nullable)
                return null;

            throw new InvalidDataException($"El campo {property.Name} es obligatorio");
        }

        // Interpretar las fechas con el formato del DataSet, independientemente de la cultura local
        if (type == typeof(DateTime))
            return DateTime.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        return Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
    }

    // Normalizar los nombres eliminando espacios y guiones bajos y usando minúsculas
    private static string Normalize(string name)
    {
        return name
            .Replace(" ", "")
            .Replace("_", "")
            .Trim().ToLowerInvariant();
    }

}