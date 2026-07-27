using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Core
{
    public class CheckoutRequest
    {
        public PaymentProvider Provider { get; set; }
        public string? Comments { get; set; }
        public Guid? PromotionId { get; set; }
    }

    public class CheckoutResponse
    {
        public OrderDTO Order { get; set; } = default!;
        public Guid PaymentId { get; set; }
        public string RedirectUrl { get; set; } = string.Empty;
        public PaymentStatus PaymentStatus { get; set; }
    }
}
