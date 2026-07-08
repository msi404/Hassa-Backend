using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities.Core;

public class OrderItem : BaseEntity
{
    public int Quantity { get; set; }
    public OrderStatus Status { get; set; }
    public Guid PricingId { get; set; }
    public Pricing Pricing { get; set; } = default!;
}