using System.Data;
using System.Reflection;


namespace TableManager.Repositorio.Mappers;

public static class DataRowMapper<T> where T : new()
{
    private static readonly PropertyInfo[] Properties = typeof(T)
        .GetProperties()
        .Where(p => p is { CanWrite: true, CanRead: true })
        .ToArray();

    public static T ToDto(DataRow row)
    {
        var dto = new T();

        foreach (var property in Properties)
        {
            if (!row.Table.Columns.Contains(property.Name)) continue;
            
            var value = row[property.Name];
            if (value == DBNull.Value) continue;
            
            var type = Nullable.GetUnderlyingType(property.PropertyType)
                ?? property.PropertyType;
            
            property.SetValue(dto, Convert.ChangeType(value, type));
        }
        
        return dto;
    }

    public static List<T> ToDtoList(DataTable table)
    {
        return table.AsEnumerable().Select(ToDto).ToList();
    }
    
    public static void ToRow(T dto, DataRow row, params string[] excludeProperties)
    {
        foreach (var property in Properties)
        {
            if (excludeProperties.Contains(property.Name)) continue;
            if (!row.Table.Columns.Contains(property.Name)) continue;
            
            row[property.Name] = property.GetValue(dto) ?? DBNull.Value;
        }
    }
}