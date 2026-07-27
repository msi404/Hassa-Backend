namespace Hassa_Backend.Models.Catalog;

public sealed class ExternalProductSnapshot
{
    public bool Found { get; set; }
    public string? Name { get; set; }
    public string? ImageUrl { get; set; }
    public string? Description { get; set; }
    public bool OutOfStock { get; set; }
    public decimal? ReferencePrice { get; set; }

    public static ExternalProductSnapshot NotFound() => new() { Found = false, OutOfStock = true };
}
