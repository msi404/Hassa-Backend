using Hassa_Backend.Models.Entities.UserManagment;
using System.ComponentModel.DataAnnotations;
namespace Hassa_Backend.Models.DTOs.Auth
{
    using Hassa_Backend.Models.Enums;

    public class LoginReqDTO
    {
        public string? Username { get; set; }
        public string? phoneNumber { get; set; }
        public required string Password { get; set; }

        [EnumDataType(typeof(OtpDeliveryChannel))]
        public OtpDeliveryChannel OtpChannel { get; set; } = OtpDeliveryChannel.SMS;
    }
    public class CustomerLogin
    {
        public string PhoneNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;

        public bool IsAuth { get; set; }

        [EnumDataType(typeof(ClientPlatform))]
        public ClientPlatform Platform { get; set; } = ClientPlatform.Web;
    }

    public class CustomerLoginRequest
    {
        [Required(ErrorMessage = "Phone number is required.")]
        [RegularExpression(@"^(78|79|75|77)\d{8}$", ErrorMessage = "Phone number must start with 78, 79, 75, or 77 and be exactly 10 digits.")]
        public string PhoneNumber { get; set; } = string.Empty;

        [EnumDataType(typeof(OtpDeliveryChannel))]
        public OtpDeliveryChannel OtpChannel { get; set; }
    }

    public class CustomerRegistration
    {
        [Required(ErrorMessage = "Phone number is required.")]
        [RegularExpression(@"^(78|79|75|77)\d{8}$", ErrorMessage = "Phone number must start with 78, 79, 75, or 77 and be exactly 10 digits.")]
        public string PhoneNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "Verification code is required.")]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "Verification code must contain exactly 6 digits.")]
        public string OtpCode { get; set; } = string.Empty;

        public DateTime BirthDay { get; set; }

        public Gender Gender { set; get; }

        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;

        [EnumDataType(typeof(ClientPlatform))]
        public ClientPlatform Platform { get; set; } = ClientPlatform.Web;
    }
}
