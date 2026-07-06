using Hassa_Backend.Entities.Models;
using Hassa_Backend.Enums;

namespace Hassa_Backend.DTOs;

public record OrderDto(
    int Id,
    string OrderNumber,
    OrderStatus OrderStatus,
    Source Source,
    Payment Payment,
    Pricing Pricing,
    Promotion Promotion,
    Delivery Delivery
)
{
    public OrderDto() : this(0, string.Empty, OrderStatus.Pending, Source.Local, new Payment(), new Pricing(), new Promotion(), new Delivery()) {}
}