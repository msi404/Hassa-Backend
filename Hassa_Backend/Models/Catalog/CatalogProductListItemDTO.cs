namespace Hassa_Backend.Models.Catalog;

public sealed class CatalogProductListItemDTO
{
    public int ExternalId { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool Available { get; set; }
    public decimal? Price { get; set; }
    public string? ImageUrl { get; set; }
}
