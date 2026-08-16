using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities.UserManagment
{
    /// Tracks a standalone "save a card, no charge" request (QiCard's nonPaymentOperation flow).
    /// Unlike Payment, this has no Order - the customer is adding a payment method, not buying anything.
    public class PaymentMethodTokenization : BaseEntity
    {
        public Guid UserId { get; set; }
        public User User { get; set; } = null!;

        public PaymentProvider Provider { get; set; }

        /// The provider's paymentId for this tokenization attempt.
        public string ProviderReference { get; set; } = string.Empty;

        public PaymentTransactionStatus Status { get; set; }

        public string? RawResponse { get; set; }
        public string? FailureReason { get; set; }
    }
}
