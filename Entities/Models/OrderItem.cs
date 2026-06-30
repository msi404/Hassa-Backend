using Hassa_Backend.Enums;

namespace Hassa_Backend.Entities.Models;

public class OrderItem : BaseEntity
{
    public int Quantity { get; set; }
    public OrderStatus Status { get; set; }
    public Pricing Pricing { get; set; }
}