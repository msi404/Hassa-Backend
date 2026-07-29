using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hassa_Backend.Models.Payments.Tabadul;

/// <summary>
/// EPG is inconsistent about errorCode: register.do returns it as a JSON number
/// (<c>{"errorCode":5,"errorMessage":"Access denied"}</c>) while the documented
/// examples show a string (<c>{"errorCode":"0"}</c>). Without this, a numeric code
/// throws during deserialization and the error message is lost.
/// </summary>
public sealed class NumberOrStringConverter : JsonConverter<string?>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType switch
        {
            JsonTokenType.String => reader.GetString(),
            JsonTokenType.Number => reader.TryGetInt64(out var number)
                ? number.ToString(CultureInfo.InvariantCulture)
                : reader.GetDouble().ToString(CultureInfo.InvariantCulture),
            JsonTokenType.Null => null,
            _ => throw new JsonException($"Unexpected token '{reader.TokenType}' where a string or number was expected.")
        };

    public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}
