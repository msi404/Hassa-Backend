using FluentValidation;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Services;

public sealed class PaymentService(
    IUnitOfWork unitOfWork,
    IValidator<PaymentCreateDTO> createValidator,
    IValidator<PaymentUpdateDTO> updateValidator)
    : ServiceBase<Payment, PaymentDTO, PaymentCreateDTO, PaymentUpdateDTO, PaymentFilterDTO>(
        unitOfWork, createValidator, updateValidator), IPaymentService
{
    protected override IQueryable<Payment> ApplyFilter(IQueryable<Payment> query, PaymentFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);
        if (filter.Provider.HasValue)
            query = query.Where(x => x.Provider == filter.Provider.Value);

        if (filter.OrderId.HasValue)
            query = query.Where(x => x.OrderId == filter.OrderId.Value);
        if (filter.PaymentType.HasValue)
            query = query.Where(x => x.PaymentType == filter.PaymentType.Value);
        if (filter.PaymentStatus.HasValue)
            query = query.Where(x => x.PaymentStatus == filter.PaymentStatus.Value);
        if (!string.IsNullOrWhiteSpace(filter.Gateway))
            query = query.Where(x => x.Gateway.Contains(filter.Gateway));
        if (!string.IsNullOrWhiteSpace(filter.PaymentId))
            query = query.Where(x => x.PaymentId.Contains(filter.PaymentId));

        return query;
    }
}
