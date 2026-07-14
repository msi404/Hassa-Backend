using System.Dynamic;
using System.Reflection;

namespace Hassa_Backend.Helpers;

public static class DataShaper
{
    public static IEnumerable<object> ShapeData<T>(this IEnumerable<T> source, string? fields)
    {
        if (source is null) return Enumerable.Empty<object>();

        var readableProperties = typeof(T)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead)
            .ToList();

        if (string.IsNullOrWhiteSpace(fields))
            return source.Cast<object>();

        var requested = fields
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(f => f.Trim())
            .ToList();

        var selected = readableProperties
            .Where(p => requested.Any(r => string.Equals(r, p.Name, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        var idProperty = readableProperties.FirstOrDefault(p =>
            string.Equals(p.Name, "Id", StringComparison.OrdinalIgnoreCase));
        if (idProperty != null && !selected.Contains(idProperty))
            selected.Insert(0, idProperty);

        if (selected.Count == 0)
            return source.Cast<object>();

        return source.Select(item =>
        {
            var shaped = new ExpandoObject();
            var target = (IDictionary<string, object?>)shaped;
            foreach (var property in selected)
                target[property.Name] = property.GetValue(item);
            return (object)shaped;
        });
    }
}
