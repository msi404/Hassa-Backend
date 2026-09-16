using System.Text.Json;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services.Payments;

public static class PaymentPaidWebhookOutbox
{
    public static Task<bool> ExistsAsync(IUnitOfWork unitOfWork, Guid paymentId, CancellationToken cancellationToken)
        => unitOfWork.Repository<PaymentPaidWebhookEvent>().FindAll(false)
            .IgnoreQueryFilters().AnyAsync(e => e.Id == paymentId, cancellationToken);

    // Called inside the payment transaction, after pending BeIN records have been added.
    // The worker can only see this event once the transaction has committed.
    public static void Enqueue(IUnitOfWork unitOfWork, Payment payment, Order order)
    {
        if (payment.PaymentStatus != PaymentStatus.Paid || order.PaymentStatus != PaymentStatus.Paid)
            throw new InvalidOperationException("Only confirmed paid payments can generate a paid webhook.");

        var now = DateTime.UtcNow;
        var payload = JsonSerializer.Serialize(new
        {
            eventId = payment.Id,
            eventType = "payment.paid",
            occurredAt = now,
            paymentId = payment.Id,
            orderId = order.Id,
            userId = order.UserId,
            status = "Paid",
            provider = payment.Provider.ToString(),
            amount = payment.Amount,
            currency = payment.Currency,
            unclaimedBeinOrderItemIds = order.OrderItems
                .Where(item => item.BeinConnectSubscription is { IsClaimed: false } &&
                    string.IsNullOrWhiteSpace(item.BeinSubscriptionJson))
                .Select(item => item.Id).OrderBy(id => id).ToArray()
        });
        unitOfWork.Repository<PaymentPaidWebhookEvent>().Create(new PaymentPaidWebhookEvent
        {
            Id = payment.Id,
            CreatedAt = now,
            Payload = payload,
            NextAttemptAt = now
        });
    }
}
