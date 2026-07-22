using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Services.Interfaces;

public interface IPaymentTransactionService
    : IServiceBase<PaymentTransactionDTO, PaymentTransactionDTO, PaymentTransactionDTO, PaymentTransactionFilterDTO>
{
}
