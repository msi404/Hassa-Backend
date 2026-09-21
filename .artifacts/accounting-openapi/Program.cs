using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Hassa_Backend.Models.DTOs.Accounting;
using Hassa_Backend.Models.DTOs.Common;

var schemas = new JsonObject();
var pending = new Queue<Type>();
var nullability = new NullabilityInfoContext();
string Name(Type t) => t.IsGenericType ? t.Name.Split('`')[0] + "Of" + string.Join("And", t.GetGenericArguments().Select(Name)) : t.Name;
JsonObject Shape(Type rawType, bool nullable = false)
{
    var t = Nullable.GetUnderlyingType(rawType) ?? rawType;
    nullable |= t != rawType;
    JsonObject node;
    if (t.IsEnum)
    {
        var names = Enum.GetNames(t);
        var values = Enum.GetValues(t).Cast<object>().Select(Convert.ToInt32).ToArray();
        bool asString = t.GetCustomAttribute<JsonConverterAttribute>()?.ConverterType == typeof(JsonStringEnumConverter);
        node = new() { ["type"] = asString ? "string" : "integer", ["enum"] = asString ? JsonSerializer.SerializeToNode(names) : JsonSerializer.SerializeToNode(values),
            ["description"] = string.Join("; ", names.Select((n, i) => $"{(asString ? n : values[i].ToString())} = {n}")),
            ["x-enumNames"] = JsonSerializer.SerializeToNode(names) };
    }
    else if (t == typeof(string)) node = new() { ["type"] = "string" };
    else if (t == typeof(bool)) node = new() { ["type"] = "boolean" };
    else if (t == typeof(int)) node = new() { ["type"] = "integer", ["format"] = "int32" };
    else if (t == typeof(decimal)) node = new() { ["type"] = "number" };
    else if (t == typeof(Guid)) node = new() { ["type"] = "string", ["format"] = "uuid" };
    else if (t == typeof(DateTime)) node = new() { ["type"] = "string", ["format"] = "date-time" };
    else if (t == typeof(DateOnly)) node = new() { ["type"] = "string", ["format"] = "date" };
    else if (t == typeof(TimeOnly)) node = new() { ["type"] = "string", ["pattern"] = @"^\d{2}:\d{2}:\d{2}(\.\d{1,7})?$", ["description"] = "Local time of day, HH:mm:ss with optional fractional seconds; no time-zone suffix." };
    else if (t.IsGenericType && (t.GetGenericTypeDefinition() == typeof(List<>) || t.GetGenericTypeDefinition() == typeof(IReadOnlyList<>)))
        node = new() { ["type"] = "array", ["items"] = Shape(t.GetGenericArguments()[0]) };
    else
    {
        pending.Enqueue(t);
        node = new() { ["$ref"] = "#/components/schemas/" + Name(t) };
    }
    if (nullable) node = new() { ["anyOf"] = new JsonArray(node, new JsonObject { ["type"] = "null" }) };
    return node;
}

foreach (var t in new[] { typeof(AccountingSummaryDTO), typeof(AccountingSalesDTO), typeof(AccountingPaidOrdersDTO), typeof(AccountingInventoryDTO), typeof(DashboardOrderDetailsDTO) })
    pending.Enqueue(typeof(BaseResponse<>).MakeGenericType(t));
while (pending.TryDequeue(out var t))
{
    var name = Name(t);
    if (schemas.ContainsKey(name)) continue;
    var properties = new JsonObject();
    var required = new JsonArray();
    schemas[name] = new JsonObject { ["type"] = "object", ["properties"] = properties, ["required"] = required };
    foreach (var property in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
    {
        var key = JsonNamingPolicy.CamelCase.ConvertName(property.Name);
        var node = Shape(property.PropertyType, nullability.Create(property).ReadState == NullabilityState.Nullable);
        if (property.SetMethod is null) node["readOnly"] = true;
        properties[key] = node;
        required.Add(key);
    }
}
File.WriteAllText(args[0], schemas.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"Exported {schemas.Count} response schemas from backend DTOs.");
