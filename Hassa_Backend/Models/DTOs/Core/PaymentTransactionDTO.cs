using Hassa_Backend.Models.DTOs;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Core
{
    public class PaymentTransactionDTO : BaseDTO
    {
        public Guid OrderId { get; set; }
        public string Provider { get; set; } = string.Empty;
        public string TransactionId { get; set; } = string.Empty;
        public string? ProviderReference { get; set; }
        public PaymentTransactionStatus Status { get; set; }
        public decimal Amount { get; set; }
        public string Currency { get; set; } = string.Empty;
        public string? FailureReason { get; set; }
    }

    public class PaymentTransactionFilterDTO : BaseFilter
    {
        public Guid? OrderId { get; set; }
        public string? Provider { get; set; }
        public string? TransactionId { get; set; }
        public PaymentTransactionStatus? Status { get; set; }
    }
}
