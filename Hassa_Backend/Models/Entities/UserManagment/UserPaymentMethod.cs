
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities.UserManagment
{
    public class UserPaymentMethod : BaseEntity
    {

        public Guid UserId { get; set; }
        public User User { get; set; } = null!;

        public PaymentType PaymentType { get; set; }
        public PaymentProvider Provider { get; set; }

        public string? LastFour { get; set; }

        /// Card issuer/scheme (e.g. "VISA", "MASTERCARD"), when the gateway reports it. Display only.
        public string? CardBrand { get; set; }

        /// Reserved for a provider-issued token that can be charged directly later.
        /// Unused today: QiCard's public API doesn't expose card tokenization/charge-by-token,
        /// so saved methods are metadata-only (see PaymentGatewayService.ApplyResultAsync) and
        /// every payment - saved method or not - still goes through the normal gateway redirect/3DS flow.
        public string Token { get; set; } = string.Empty;

        public bool IsDefault { get; set; } = false;

        
    }
}