namespace Hassa_Backend.Models.Catalog;

public sealed class CatalogProductListItemDTO
{
    public int ExternalId { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool Available { get; set; }
    public decimal? Price { get; set; }
    public string? ImageUrl { get; set; }

    /// <summary>
    /// The provider's raw reported product type, when the provider exposes one (e.g. Nojoom's
    /// "type" field). Null for providers that don't report it, such as LikeCard.
    /// </summary>
    public string? ProductType { get; set; }
}
