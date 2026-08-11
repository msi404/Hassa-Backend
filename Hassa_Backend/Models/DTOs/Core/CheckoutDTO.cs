using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Core
{
    public class CheckoutRequest
    {
        public PaymentProvider Provider { get; set; }
        public Guid DeliveryAddressId { get; set; }
        public string? Comments { get; set; }
        public Guid? PromotionId { get; set; }
        public string? PromoCode { get; set; }

        /// True when checking out from the mobile app (QiCard mobile SDK) rather than a browser.
        public bool AppChannel { get; set; }
    }

    public class CheckoutResponse
    {
        public OrderDTO Order { get; set; } = default!;
        public Guid PaymentId { get; set; }
        public string RedirectUrl { get; set; } = string.Empty;
        public PaymentStatus PaymentStatus { get; set; }
    }

    public class PromotionPreviewRequest
    {
        public string PromoCode { get; set; } = string.Empty;
    }

    public class PromotionPreviewResponse
    {
        public Guid PromotionId { get; set; }
        public string PromoCode { get; set; } = string.Empty;
        public decimal Subtotal { get; set; }
        public decimal ExistingDiscountAmount { get; set; }
        public decimal PromotionDiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
    }

    public class PaymentProviderFailureDTO
    {
        public PaymentProvider Provider { get; set; }
        public bool ReachedProvider { get; set; }
        public int? ProviderStatusCode { get; set; }
        public string? ProviderErrorCode { get; set; }
    }
}
