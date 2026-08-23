
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities.UserManagment
{
    public class UserPaymentMethod : BaseEntity
    {

        public Guid UserId { get; set; }
        public User User { get; set; } = null!;

        public PaymentType PaymentType { get; set; }
        public PaymentProvider Provider { get; set; }

        /// <summary>
        /// Pending while the provider-hosted setup is in progress; Active only after a usable
        /// token has been verified and encrypted.
        /// </summary>
        public UserPaymentMethodStatus Status { get; set; } = UserPaymentMethodStatus.Active;

        public string? LastFour { get; set; }

        /// Card issuer/scheme (e.g. "VISA", "MASTERCARD"), when the gateway reports it. Display only.
        public string? CardBrand { get; set; }

        /// Encrypted provider token (QiCard payment token) or binding id (Tabadul), protected via
        /// IDataProtection - see UserPaymentMethodService's "hassa-dp:v1:" prefix convention (same
        /// one FulfillmentService uses for CardIssuance.EncryptedSerial). Empty when the gateway
        /// didn't report a token for this method (e.g. a plain non-tokenized payment, or Tabadul
        /// when binding capture didn't succeed) - such methods display but can't be charged directly.
        public string Token { get; set; } = string.Empty;

        /// <summary>
        /// SHA-256 fingerprint used only to identify the same provider token without decrypting
        /// every saved method. This is not usable for charging.
        /// </summary>
        public string? TokenFingerprint { get; set; }

        /// QiCard's token kind (AUTH/NON_RECUR/UNAUTH). Null for Tabadul or when no token was captured.
        public string? TokenType { get; set; }

        /// QiCard's token expiry ("validTo"). Null for Tabadul or when unknown.
        public DateTime? TokenExpiresAt { get; set; }

        /// The provider's paymentId/orderId that produced Token, for audit/debugging.
        public string? ProviderReference { get; set; }

        /// <summary>Safe, user-facing reason a setup attempt failed. Raw gateway payloads are not stored here.</summary>
        public string? FailureReason { get; set; }

        public bool IsDefault { get; set; } = false;

        
    }
}
