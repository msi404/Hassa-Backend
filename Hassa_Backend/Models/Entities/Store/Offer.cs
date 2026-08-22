namespace Hassa_Backend.Models.Entities.Store;

public class Offer : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImagePath { get; set; }
    public decimal DiscountPrice { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }

    public ICollection<OfferItem> Items { get; set; } = new List<OfferItem>();
    public ICollection<Core.Order> Orders { get; set; } = new List<Core.Order>();
}
