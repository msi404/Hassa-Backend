namespace Hassa_Backend.Models.Entities.Store;

public class OfferItem : BaseEntity
{
    public Guid OfferId { get; set; }
    public Offer Offer { get; set; } = default!;

    public Guid ProductId { get; set; }
    public Product Product { get; set; } = default!;

    public int DisplayOrder { get; set; }
}
