using System.Text.Json;
using Hassa_Backend.Models.Catalog;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Services.Catalog;

public sealed class NojoomCatalogProvider(ICardsService cardsService) : ICatalogProviderClient
{
    private static readonly string[] IdKeys = ["companyCardTypeId", "cardTypeId", "id"];
    private static readonly string[] NameKeys = ["name", "cardName", "title"];
    private static readonly string[] ImageKeys = ["image", "imageUrl", "icon", "cover"];
    private static readonly string[] AvailableKeys = ["available", "inStock", "isActive", "in_stock"];
    private static readonly string[] PriceKeys = ["price", "salePrice"];
    private static readonly string[] DescriptionKeys = ["description"];
    private static readonly string[] TypeKeys = ["type"];

    public ProductSource Source => ProductSource.Nojoom;

    public async Task<ExternalProductSnapshot> GetProductAsync(int externalProductId, CancellationToken cancellationToken = default)
    {
        var elements = await GetAllProductElementsAsync(cancellationToken);
        var match = elements.FirstOrDefault(e => MatchesId(e, externalProductId));

        return match.ValueKind == JsonValueKind.Undefined ? ExternalProductSnapshot.NotFound() : ToSnapshot(match);
    }

    public async Task<List<CatalogProductListItemDTO>> ListProductsAsync(int? categoryId, CancellationToken cancellationToken = default)
    {
        // Nojoom (companyDashboard/cards) has no category concept; categoryId is ignored.
        var elements = await GetAllProductElementsAsync(cancellationToken);

        return elements.Select(e => new CatalogProductListItemDTO
        {
            ExternalId = GetId(e) ?? 0,
            Name = GetString(e, NameKeys) ?? string.Empty,
            Available = GetBool(e, AvailableKeys) ?? true,
            Price = GetDecimal(e, PriceKeys),
            ImageUrl = GetString(e, ImageKeys),
            ProductType = GetString(e, TypeKeys)
        }).ToList();
    }

    private async Task<List<JsonElement>> GetAllProductElementsAsync(CancellationToken cancellationToken)
    {
        var root = await cardsService.GetCardsAsync(cancellationToken);

        var results = new List<JsonElement>();
        CollectProductElements(root, results);
        return results;
    }

    private static void CollectProductElements(JsonElement element, List<JsonElement> results)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                if (GetId(element) is not null)
                {
                    results.Add(element);
                    return;
                }

                foreach (var property in element.EnumerateObject())
                    CollectProductElements(property.Value, results);
                break;

            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                    CollectProductElements(item, results);
                break;
        }
    }

    private static bool MatchesId(JsonElement element, int externalProductId)
        => GetId(element) == externalProductId;

    private static int? GetId(JsonElement element)
    {
        foreach (var key in IdKeys)
        {
            if (!element.TryGetProperty(key, out var value))
                continue;

            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n))
                return n;
            if (value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out var parsed))
                return parsed;
        }
        return null;
    }

    private static ExternalProductSnapshot ToSnapshot(JsonElement element)
    {
        var available = GetBool(element, AvailableKeys);

        return new ExternalProductSnapshot
        {
            Found = true,
            Name = GetString(element, NameKeys),
            ImageUrl = GetString(element, ImageKeys),
            Description = GetString(element, DescriptionKeys),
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
