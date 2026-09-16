using System.Text.Json;

namespace Hassa_Backend.Services.BeinConnect;

public static class BeinSubscriptionPayload
{
    // Provider JSON is also returned by fulfillment/history, including historical payloads.
    // Remove internal plan identifiers at every depth before exposing it to clients.
    public static JsonElement ForClient(JsonElement subscription)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
            WritePublicValue(writer, subscription);
        using var document = JsonDocument.Parse(stream.ToArray());
        return document.RootElement.Clone();
    }

    private static void WritePublicValue(Utf8JsonWriter writer, JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            writer.WriteStartObject();
            foreach (var property in value.EnumerateObject())
            {
                var name = property.Name.Replace("_", "").Replace("-", "").ToLowerInvariant();
                if (name is "planid" or "premiumplanid" or "permuimplanid")
                    continue;
                writer.WritePropertyName(property.Name);
                WritePublicValue(writer, property.Value);
            }
            writer.WriteEndObject();
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            writer.WriteStartArray();
            foreach (var item in value.EnumerateArray())
                WritePublicValue(writer, item);
            writer.WriteEndArray();
        }
        else
        {
            value.WriteTo(writer);
        }
    }
}
