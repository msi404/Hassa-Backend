using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Services.Interfaces;

public interface IPaymentService
    : IServiceBase<PaymentDTO, PaymentCreateDTO, PaymentUpdateDTO, PaymentFilterDTO>
{
}
