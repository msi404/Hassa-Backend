using System.ComponentModel.DataAnnotations;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Auth.OTP
{
    public class OTPVerificationDTO
    {

        public string PhoneNumber { get; set; } = string.Empty;
        public string OTPCode { get; set; } = string.Empty;
        
        [EnumDataType(typeof(ClientPlatform))]
        public ClientPlatform Platform { get; set; } = ClientPlatform.Web;
    }

    public class OtpEntry
    {
        public object SyncRoot { get; } = new();
        public string Key { get; set; } = default!;
        public string CodeHash { get; set; } = default!; 
        public byte[] Salt { get; set; } = default!; 
        public DateTimeOffset ExpiresAt { get; set; }
        public int RemainingAttempts { get; set; } = 3;
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    }
}
