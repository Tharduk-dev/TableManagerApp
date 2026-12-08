using System.Data;
using System.Reflection;


namespace TableManager.Repositorio.Mappers;

/// <summary>
/// Convierte entre DataRow y objetos del modelo mediante reflection
/// Relaciona columnas y propiedades por nombre para evitar mapeos manuales repetidos
/// </summary>
public static class DataRowMapper<T> where T : new()
{
    // Obtener una sola vez las propiedades que permiten lectura y escritura para este tipo
    private static readonly PropertyInfo[] Properties = typeof(T)
        .GetProperties()
        .Where(p => p is { CanWrite: true, CanRead: true })
        .ToArray();

    // Crear un objeto a partir de una fila del DataTable
    public static T ToDto(DataRow row)
    {
        var dto = new T();

        foreach (var property in Properties)
        {
            // Ignorar las propiedades que no tienen una columna correspondiente
            if (!row.Table.Columns.Contains(property.Name)) continue;
            
            var value = row[property.Name];
            // Conservar el valor inicial de la propiedad si la columna contiene DBNull
            if (value == DBNull.Value) continue;
            
            // Obtener el tipo subyacente cuando la propiedad admite null
            var type = Nullable.GetUnderlyingType(property.PropertyType)
                ?? property.PropertyType;
            
            property.SetValue(dto, Convert.ChangeType(value, type));
        }
        
        return dto;
    }

    // Convertir las filas de la tabla a una lista de objetos
    public static List<T> ToDtoList(DataTable table)
    {
        return table.AsEnumerable().Select(ToDto).ToList();
    }
    
    // Copiar valores del objeto a una fila, con posibilidad de excluir propiedades como el ID
    public static void ToRow(T dto, DataRow row, params string[] excludeProperties)
    {
        foreach (var property in Properties)
        {
            if (excludeProperties.Contains(property.Name)) continue;
            if (!row.Table.Columns.Contains(property.Name)) continue;
            
            // Representar los valores null de C# como DBNull en el DataTable
            row[property.Name] = property.GetValue(dto) ?? DBNull.Value;
        }
    }
}