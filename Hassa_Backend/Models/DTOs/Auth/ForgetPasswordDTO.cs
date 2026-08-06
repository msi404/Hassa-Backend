namespace Hassa_Backend.Models.DTOs.Auth
{
    using Hassa_Backend.Models.Enums;
    using System.ComponentModel.DataAnnotations;

    public class ForgetPasswordDTO
    {
        public string PhoneNumber { get; set; }

        [EnumDataType(typeof(OtpDeliveryChannel))]
        public OtpDeliveryChannel OtpChannel { get; set; }
    }

    public class ForgetPasswordVerifyDTO
    {
        public string PhoneNumber { get; set; }
        public string OTPCode { get; set; }
        public string NewPassword { get; set; }
    }
}
