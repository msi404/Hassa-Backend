using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities;

public class Order : BaseEntity
{
    public string OrderNumber { get; set; }
    public OrderStatus Status { get; set; }
    public Source Source { get; set; }
    public string Comments { get; set; }
    public Guid PaymentId { get; set; }
    public Payment Payment { get; set; }
    public Guid PricingId { get; set; }
    public Pricing Pricing { get; set; }
    public Guid PromotionId { get; set; }
    public Promotion Promotion { get; set; }
    public Guid DeliveryId { get; set; }
    public Delivery Delivery { get; set; }
    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
}