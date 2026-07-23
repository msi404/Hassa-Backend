using FluentValidation;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Services;

public sealed class PaymentTransactionService(
    IUnitOfWork unitOfWork,
    IValidator<PaymentTransactionDTO>? createValidator = null,
    IValidator<PaymentTransactionDTO>? updateValidator = null)
    : ServiceBase<PaymentTransaction, PaymentTransactionDTO, PaymentTransactionDTO, PaymentTransactionDTO, PaymentTransactionFilterDTO>(
        unitOfWork, createValidator, updateValidator), IPaymentTransactionService
{
    protected override IQueryable<PaymentTransaction> ApplyFilter(IQueryable<PaymentTransaction> query, PaymentTransactionFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);

        if (filter.OrderId.HasValue)
            query = query.Where(x => x.OrderId == filter.OrderId.Value);
        if (!string.IsNullOrWhiteSpace(filter.Provider))
            query = query.Where(x => x.Provider.Contains(filter.Provider));
        if (!string.IsNullOrWhiteSpace(filter.TransactionId))
            query = query.Where(x => x.TransactionId.Contains(filter.TransactionId));
        if (filter.Status.HasValue)
            query = query.Where(x => x.Status == filter.Status.Value);

        return query;
    }
}
