using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Core
{
    public class PaymentDTO : BaseDTO
    {
        public PaymentType PaymentType { get; set; }
        public PaymentStatus PaymentStatus { get; set; }
        public PaymentProvider Provider { get; set; }
        public decimal Amount { get; set; }
        public string Currency { get; set; } = "IQD";
        public string ProviderReference { get; set; } = string.Empty;
        public string RedirectUrl { get; set; } = string.Empty;
        public string Gateway { get; set; } = string.Empty;
        public string PaymentId { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;
        public string GatewayResponse { get; set; } = string.Empty;
    }

    public class PaymentCreateDTO
    {
        public PaymentType PaymentType { get; set; }
        public PaymentStatus PaymentStatus { get; set; }
        public string Gateway { get; set; } = string.Empty;
        public string PaymentId { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;
        public string GatewayResponse { get; set; } = string.Empty;
    }

    public class PaymentUpdateDTO
    {
        public PaymentType PaymentType { get; set; }
        public PaymentStatus PaymentStatus { get; set; }
        public string Gateway { get; set; } = string.Empty;
        public string PaymentId { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;
        public string GatewayResponse { get; set; } = string.Empty;
    }

    public class PaymentFilterDTO : BaseFilter
    {
        public PaymentType? PaymentType { get; set; }
        public PaymentStatus? PaymentStatus { get; set; }
        public string? Gateway { get; set; }
        public string? PaymentId { get; set; }
    }
}
