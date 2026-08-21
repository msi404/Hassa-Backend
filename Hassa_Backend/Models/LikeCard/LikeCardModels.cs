using System.Text.Json;

namespace Hassa_Backend.Models.LikeCard;

public sealed class LikeCardApiException(
    string message,
    int? providerStatusCode = null,
    Exception? innerException = null) : Exception(message, innerException)
{
    public int? ProviderStatusCode { get; } = providerStatusCode;
}

public sealed class LikeCardBalanceResult
{
    public bool IsSuccess { get; set; }
    public decimal? Balance { get; set; }
    public string RawJson { get; set; } = string.Empty;

    public static LikeCardBalanceResult From(JsonElement root, string rawJson)
    {
        var result = new LikeCardBalanceResult { RawJson = rawJson };

        if (LikeCardJson.TryGetDecimal(root, out var balance, "balance", "walletBalance", "credit"))
        {
            result.Balance = balance;
            result.IsSuccess = true;
        }

        return result;
    }
}

public sealed class LikeCardProduct
{
    public int ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool Available { get; set; }
    public decimal? Price { get; set; }
    public string? ImageUrl { get; set; }
    public string RawJson { get; set; } = string.Empty;

    public static LikeCardProduct From(JsonElement element)
    {
        var product = new LikeCardProduct { RawJson = element.GetRawText() };

        if (LikeCardJson.TryGetInt(element, out var id, "productId", "id"))
            product.ProductId = id;

        product.Name = LikeCardJson.GetString(element, "productName", "name") ?? string.Empty;
        product.Available = LikeCardJson.GetBool(element, "available") ?? false;

        if (LikeCardJson.TryGetDecimal(element, out var price, "price", "sellPrice", "salePrice"))
            product.Price = price;

        product.ImageUrl = LikeCardJson.GetString(
            element,
            "productImage",
            "productImageWhiteLabel",
            "image",
            "imageUrl",
            "icon");

        return product;
    }
}

public sealed class LikeCardBulkOrderResult
{
    public bool IsSuccess { get; set; }
    public string? BulkOrderId { get; set; }
    public string RawJson { get; set; } = string.Empty;

    public static LikeCardBulkOrderResult From(JsonElement root, string rawJson)
    {
        var result = new LikeCardBulkOrderResult { RawJson = rawJson };

        var bulkOrderId = LikeCardJson.GetString(root, "bulkOrderId");
        if (!string.IsNullOrWhiteSpace(bulkOrderId))
        {
            result.BulkOrderId = bulkOrderId;
            result.IsSuccess = true;
        }

        return result;
    }
}

public sealed class LikeCardSerial
{
    public string SerialCode { get; set; } = string.Empty;
    public string? ValidTo { get; set; }
}

public sealed class LikeCardOrderDetail
{
    public int ProductId { get; set; }
    public List<LikeCardSerial> Serials { get; set; } = [];
}

public sealed class LikeCardBulkOrderDetailsResult
{
    public bool IsSuccess { get; set; }
    public List<LikeCardOrderDetail> Orders { get; set; } = [];
    public string RawJson { get; set; } = string.Empty;

    public static LikeCardBulkOrderDetailsResult From(JsonElement root, string rawJson)
    {
        var result = new LikeCardBulkOrderDetailsResult { RawJson = rawJson };

        if (!root.TryGetProperty("orders", out var ordersElement) || ordersElement.ValueKind != JsonValueKind.Array)
            return result;

        foreach (var orderElement in ordersElement.EnumerateArray())
        {
            var detail = new LikeCardOrderDetail();

            if (LikeCardJson.TryGetInt(orderElement, out var productId, "productId"))
                detail.ProductId = productId;

            if (orderElement.TryGetProperty("serials", out var serialsElement) && serialsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var serialElement in serialsElement.EnumerateArray())
                {
                    detail.Serials.Add(new LikeCardSerial
                    {
                        SerialCode = LikeCardJson.GetString(serialElement, "serialCode") ?? string.Empty,
                        ValidTo = LikeCardJson.GetString(serialElement, "validTo")
                    });
                }
            }

            result.Orders.Add(detail);
        }

        result.IsSuccess = result.Orders.Count > 0;
        return result;
    }
}

internal static class LikeCardJson
{
    public static string? GetString(JsonElement obj, params string[] keys)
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

    public static bool? GetBool(JsonElement obj, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out var value))
            {
                if (value.ValueKind == JsonValueKind.True) return true;
                if (value.ValueKind == JsonValueKind.False) return false;
                if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n)) return n != 0;
            }
        }
        return null;
    }

    public static bool TryGetInt(JsonElement obj, out int value, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out var element))
            {
                if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out value))
                    return true;
                if (element.ValueKind == JsonValueKind.String && int.TryParse(element.GetString(), out value))
                    return true;
            }
        }
        value = 0;
        return false;
    }

    public static bool TryGetDecimal(JsonElement obj, out decimal value, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out var element))
            {
                if (element.ValueKind == JsonValueKind.Number && element.TryGetDecimal(out value))
                    return true;
                if (element.ValueKind == JsonValueKind.String && decimal.TryParse(element.GetString(), out value))
                    return true;
            }
        }
        value = 0;
        return false;
    }
}
