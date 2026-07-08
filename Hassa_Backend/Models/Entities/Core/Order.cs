using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities.Core;

public class Order : BaseEntity
{
    public string OrderNumber { get; set; } = string.Empty;
    public OrderStatus Status { get; set; }
    public Source Source { get; set; }
    public string Comments { get; set; } = string.Empty;
    public Guid PaymentId { get; set; }
    public Payment Payment { get; set; } = default!;
    public Guid PricingId { get; set; }
    public Pricing Pricing { get; set; } = default!;
    public Guid PromotionId { get; set; }
    public Promotion Promotion { get; set; } = default!;
    public Guid DeliveryId { get; set; }
    public Delivery Delivery { get; set; } = default!;
    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
}
// needs more inhancments please contact me for more info 