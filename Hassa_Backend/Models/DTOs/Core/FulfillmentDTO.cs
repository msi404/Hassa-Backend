using System.Text.Json;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Core
{
    public class ConfirmPaymentRequest
    {
        /// Optional when Token is sent - the payment is then taken from the signed token.
        public Guid PaymentId { get; set; }

        /// Raw ZainCash redirect JWT (successUrl/failureUrl ?token=...), passed through unchanged.
        public string? Token { get; set; }
    }

    public class IssuedCardDTO
    {
        public Guid CardId { get; set; }
        public Guid OrderItemId { get; set; }
        public int ApiProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string? AccountType { get; set; }
        public string? ProductType { get; set; }
        public string SerialCode { get; set; } = string.Empty;
        public string? ValidTo { get; set; }
        public CardIssuanceStatus Status { get; set; }
        public bool RequiresBeinActivation { get; set; }
        public JsonElement? BeinSubscription { get; set; }
    }

    /// <summary>
    /// Order-history view of an issued card - deliberately excludes the redeemable code.
    /// Call the reveal endpoint to get the actual code for one card at a time.
    /// </summary>
    public class IssuedCardSummaryDTO
    {
        public Guid CardId { get; set; }
        public Guid OrderItemId { get; set; }
        public int ApiProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string? AccountType { get; set; }
        public string? ProductType { get; set; }
        public string? ValidTo { get; set; }
        public CardIssuanceStatus Status { get; set; }
        public bool RequiresBeinActivation { get; set; }
        public JsonElement? BeinSubscription { get; set; }
    }

    public class OrderHistoryDetailDTO
    {
        public OrderDTO Order { get; set; } = default!;
        public List<IssuedCardSummaryDTO> Cards { get; set; } = new();
    }

    public class FulfillmentResponse
    {
        public const string LikeCardInsufficientBalanceErrorCode = "LIKECARD_INSUFFICIENT_BALANCE";
        public const string PaymentVerificationUnavailableErrorCode = "PAYMENT_VERIFICATION_UNAVAILABLE";

        public OrderDTO Order { get; set; } = default!;
        public PaymentStatus PaymentStatus { get; set; }
        public bool Fulfilled { get; set; }
        public string? Error { get; set; }
        public string? ErrorCode { get; set; }
        public bool CanRetry { get; set; }
        public List<IssuedCardDTO> Cards { get; set; } = new();
    }
}
