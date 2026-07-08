using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Core
{
    public class PaymentDTO : BaseDTO
    {
        public PaymentType PaymentType { get; set; }
        public PaymentStatus PaymentStatus { get; set; }
        public string Gateway { get; set; } = string.Empty;
        public string PaymentId { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;
        public string GatewayResponse { get; set; } = string.Empty;
    }
}
