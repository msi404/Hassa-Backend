using System.Text.Json;

namespace Hassa_Backend.Models.Nojoom
{
    public sealed class NojoomHoldResult
    {
        public bool IsSuccess { get; set; }
        public string? HoldId { get; set; }
        public string RawJson { get; set; } = string.Empty;

        public static NojoomHoldResult From(string rawJson)
        {
            var result = new NojoomHoldResult { RawJson = rawJson };

            if (NojoomJson.TryFindString(rawJson, out var holdId, "hold_id", "holdId", "id"))
            {
                result.HoldId = holdId;
                result.IsSuccess = !string.IsNullOrWhiteSpace(holdId);
            }

            return result;
        }
    }

    public sealed class NojoomPurchaseResult
    {
        public bool IsSuccess { get; set; }
        public string? CardCode { get; set; }
        public int? CardId { get; set; }
        public string? CardStatus { get; set; }
        public string? HoldId { get; set; }
        public string? ReceivedDate { get; set; }
        public string? ProductionType { get; set; }
        public string RawJson { get; set; } = string.Empty;

        public static NojoomPurchaseResult From(string rawJson)
        {
            var result = new NojoomPurchaseResult { RawJson = rawJson };

            if (NojoomJson.TryFindObjectWith(rawJson, "code", out var card))
            {
                result.CardCode = NojoomJson.ReadString(card, "code", "card_code", "cardCode", "pin");
                result.CardId = NojoomJson.ReadInt(card, "id", "card_id", "cardId");
                result.CardStatus = NojoomJson.ReadString(card, "status");
                result.HoldId = NojoomJson.ReadString(card, "hold_id", "holdId");
                result.ReceivedDate = NojoomJson.ReadString(card, "received_date", "receivedDate");
                result.ProductionType = NojoomJson.ReadString(card, "production_type", "productionType");
            }

            result.IsSuccess = !string.IsNullOrWhiteSpace(result.CardCode);
            return result;
        }
    }

    internal static class NojoomJson
    {
        public static bool TryFindString(string rawJson, out string? value, params string[] keys)
        {
            value = null;
            if (string.IsNullOrWhiteSpace(rawJson))
                return false;

            try
            {
                using var document = JsonDocument.Parse(rawJson);
                return TryFindString(document.RootElement, keys, out value);
            }
            catch (JsonException)
            {
                return false;
            }
        }

        public static bool TryFindObjectWith(string rawJson, string requiredKey, out JsonElement found)
        {
            found = default;
            if (string.IsNullOrWhiteSpace(rawJson))
                return false;

            try
            {
                using var document = JsonDocument.Parse(rawJson);
                if (TryFindObjectWith(document.RootElement, requiredKey, out var element))
                {
                    found = element.Clone();
                    return true;
                }
            }
            catch (JsonException)
            {
            }

            return false;
        }

        public static string? ReadString(JsonElement obj, params string[] keys)
        {
            foreach (var key in keys)
            {
                if (obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out var value))
                {
                    var s = value.ValueKind switch
                    {
                        JsonValueKind.String => value.GetString(),
                        JsonValueKind.Number => value.GetRawText(),
                        _ => null
                    };
                    if (!string.IsNullOrWhiteSpace(s))
                        return s;
                }
            }
            return null;
        }

        public static int? ReadInt(JsonElement obj, params string[] keys)
        {
            foreach (var key in keys)
            {
                if (obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out var value))
                {
                    if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n))
                        return n;
                    if (value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out var parsed))
                        return parsed;
                }
            }
            return null;
        }

        private static bool TryFindObjectWith(JsonElement element, string requiredKey, out JsonElement found)
        {
            found = default;

            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    if (element.TryGetProperty(requiredKey, out _))
                    {
                        found = element;
                        return true;
                    }
                    foreach (var property in element.EnumerateObject())
                    {
                        if (TryFindObjectWith(property.Value, requiredKey, out found))
                            return true;
                    }
                    break;

                case JsonValueKind.Array:
                    foreach (var item in element.EnumerateArray())
                    {
                        if (TryFindObjectWith(item, requiredKey, out found))
                            return true;
                    }
                    break;
            }

            return false;
        }

        private static bool TryFindString(JsonElement element, string[] keys, out string? value)
        {
            value = null;

            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var property in element.EnumerateObject())
                    {
                        foreach (var key in keys)
                        {
                            if (string.Equals(property.Name, key, StringComparison.OrdinalIgnoreCase))
                            {
                                value = property.Value.ValueKind switch
                                {
                                    JsonValueKind.String => property.Value.GetString(),
                                    JsonValueKind.Number => property.Value.GetRawText(),
                                    _ => null
                                };

                                if (!string.IsNullOrWhiteSpace(value))
                                    return true;
                            }
                        }

                        if (TryFindString(property.Value, keys, out value))
                            return true;
                    }
                    break;

                case JsonValueKind.Array:
                    foreach (var item in element.EnumerateArray())
                    {
                        if (TryFindString(item, keys, out value))
                            return true;
                    }
                    break;
            }

            return false;
        }
    }
}
