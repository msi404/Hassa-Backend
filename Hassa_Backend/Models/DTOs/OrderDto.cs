using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs;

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