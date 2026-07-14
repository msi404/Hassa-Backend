using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Core
{
    public class OrderItemDTO : BaseDTO
    {
        public int Quantity { get; set; }
        public OrderStatus Status { get; set; }
        public Guid PricingId { get; set; }
        public Pricing Pricing { get; set; } = default!;
    }

    public class OrderItemCreateDTO
    {
        public int Quantity { get; set; }
        public OrderStatus Status { get; set; }
        public Guid PricingId { get; set; }
    }

    public class OrderItemUpdateDTO
    {
        public int Quantity { get; set; }
        public OrderStatus Status { get; set; }
        public Guid PricingId { get; set; }
    }

    public class OrderItemFilterDTO : BaseFilter
    {
        public int? Quantity { get; set; }
        public OrderStatus? Status { get; set; }
        public Guid? PricingId { get; set; }
    }
}
