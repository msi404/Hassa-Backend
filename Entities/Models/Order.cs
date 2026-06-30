using Hassa_Backend.Enums;

namespace Hassa_Backend.Entities.Models;

public class Order : BaseEntity
{
    public string OrderNumber { get; set; }
    public OrderStatus Status { get; set; }
    public Source Source { get; set; }
    public string Comments { get; set; }
    public Payment Payment { get; set; }
    public Pricing Pricing { get; set; }
    public Promotion Promotion { get; set; }
    public Delivery Delivery { get; set; }
    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
}