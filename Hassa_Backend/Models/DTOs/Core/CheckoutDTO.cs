using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Core
{
    public class CheckoutRequest
    {
        public PaymentProvider Provider { get; set; }
        public Guid? DeliveryAddressId { get; set; }
        public string? Comments { get; set; }
        public string? PromoCode { get; set; }

        /// True when checking out from the mobile app (QiCard mobile SDK) rather than a browser.
        public bool AppChannel { get; set; }

        /// Charge a previously saved payment method directly instead of starting a fresh redirect.
        /// When set, the saved method's own provider is used and Provider above is ignored.
        public Guid? PaymentMethodId { get; set; }

        /// Request token generation while paying with a new card. Mutually exclusive with
        /// PaymentMethodId because an already-saved method does not need to be saved again.
        public bool SavePaymentMethod { get; set; }

    }

    public sealed class InstantCheckoutRequest : CheckoutRequest
    {
        public Guid ProductId { get; set; }
        public int Quantity { get; set; } = 1;

        /// Delivery details for this purchase. These are required when the selected product
        /// needs physical delivery because instant checkout does not use the cart's saved details.
        public DeliveryInformationRequest? DeliveryInformation { get; set; }
    }

    public class CheckoutResponse
    {
        public PaymentProvider Provider { get; set; }
        public OrderDTO Order { get; set; } = default!;
        public Guid PaymentId { get; set; }
        public Guid? TokenizationId { get; set; }
        public string RedirectUrl { get; set; } = string.Empty;
        public PaymentStatus PaymentStatus { get; set; }
    }

    public sealed class DeliveryInformationRequest
    {
        public string RecipientName { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string? AdditionalPhoneNumber { get; set; }
        public DeliveryTimeSlot? PreferredDeliveryTime { get; set; }
        public string? Note { get; set; }
    }

    public sealed class DeliveryInformationResponse
    {
        public string RecipientName { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string? AdditionalPhoneNumber { get; set; }
        public DeliveryTimeSlot PreferredDeliveryTime { get; set; }
        public string? Note { get; set; }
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
        public decimal DeliveryFee { get; set; }
        public decimal TotalAmount { get; set; }
        
        public DiscountType DiscountType { get; set; }
        public decimal DiscountAmount { get; set; }
        
    }

    public class PaymentProviderFailureDTO
    {
        public PaymentProvider Provider { get; set; }
        public bool ReachedProvider { get; set; }
        public int? ProviderStatusCode { get; set; }
        public string? ProviderErrorCode { get; set; }
    }
}
