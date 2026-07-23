using System.Text.Json;
using Hassa_Backend.Models.Catalog;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Services.Catalog;

public sealed class NojoomCatalogProvider(ICardsService cardsService, ILogger<NojoomCatalogProvider> logger) : ICatalogProviderClient
{
    private static readonly string[] IdKeys = ["companyCardTypeId", "cardTypeId", "id"];
    private static readonly string[] NameKeys = ["name", "cardName", "title"];
    private static readonly string[] ImageKeys = ["image", "imageUrl", "icon"];
    private static readonly string[] AvailableKeys = ["available", "inStock", "isActive"];
    private static readonly string[] PriceKeys = ["price", "salePrice"];

    public ProductSource Source => ProductSource.Nojoom;

    public async Task<ExternalProductSnapshot> GetProductAsync(int externalProductId, CancellationToken cancellationToken = default)
    {
        JsonElement root;
        try
        {
            root = await cardsService.GetCardsAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to fetch Nojoom catalog while resolving product {ProductId}", externalProductId);
            return ExternalProductSnapshot.NotFound();
        }

        return FindProduct(root, externalProductId) ?? ExternalProductSnapshot.NotFound();
    }

    private static ExternalProductSnapshot? FindProduct(JsonElement element, int externalProductId)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                if (MatchesId(element, externalProductId))
                    return ToSnapshot(element);

                foreach (var property in element.EnumerateObject())
                {
                    var found = FindProduct(property.Value, externalProductId);
                    if (found is not null)
                        return found;
                }
                break;

            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    var found = FindProduct(item, externalProductId);
                    if (found is not null)
                        return found;
                }
                break;
        }

        return null;
    }

    private static bool MatchesId(JsonElement element, int externalProductId)
    {
        foreach (var key in IdKeys)
        {
            if (!element.TryGetProperty(key, out var value))
                continue;

            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n) && n == externalProductId)
                return true;
            if (value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out var parsed) && parsed == externalProductId)
                return true;
        }
        return false;
    }

    private static ExternalProductSnapshot ToSnapshot(JsonElement element)
    {
        var available = GetBool(element, AvailableKeys);

        return new ExternalProductSnapshot
        {
            Found = true,
            Name = GetString(element, NameKeys),
            ImageUrl = GetString(element, ImageKeys),
            ReferencePrice = GetDecimal(element, PriceKeys),
            OutOfStock = available is false
        };
    }

    private static string? GetString(JsonElement obj, string[] keys)
    {
        foreach (var key in keys)
        {
            if (obj.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String)
            {
                var s = value.GetString();
                if (!string.IsNullOrWhiteSpace(s))
                    return s;
            }
        }
        return null;
    }

    private static bool? GetBool(JsonElement obj, string[] keys)
    {
        foreach (var key in keys)
        {
            if (!obj.TryGetProperty(key, out var value))
                continue;

            if (value.ValueKind == JsonValueKind.True) return true;
            if (value.ValueKind == JsonValueKind.False) return false;
            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n)) return n != 0;
        }
        return null;
    }

    private static decimal? GetDecimal(JsonElement obj, string[] keys)
    {
        foreach (var key in keys)
        {
            if (!obj.TryGetProperty(key, out var value))
                continue;

            if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var d)) return d;
            if (value.ValueKind == JsonValueKind.String && decimal.TryParse(value.GetString(), out var parsed)) return parsed;
        }
        return null;
    }
}
