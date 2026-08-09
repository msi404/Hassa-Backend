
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

        public string Token { get; set; } = string.Empty;

        public bool IsDefault { get; set; } = false;

        
    }
}