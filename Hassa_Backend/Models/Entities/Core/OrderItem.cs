using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities.Core;

public class OrderItem : BaseEntity
{
    public int Quantity { get; set; }
    public OrderStatus Status { get; set; }
    public Guid PricingId { get; set; }
    public Pricing Pricing { get; set; } = default!;
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = default!;

    public string? HoldId { get; set; }
    public string? CardCode { get; set; }
    public int? CardId { get; set; }
    public string? CardStatus { get; set; }
    public string? ReceivedDate { get; set; }
    public string? ProductionType { get; set; }
    public string? FulfillmentError { get; set; }
    public DateTime? DeliveredAt { get; set; }
}