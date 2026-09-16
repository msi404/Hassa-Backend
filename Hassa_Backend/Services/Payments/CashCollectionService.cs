using System.Text.Json;
using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.BeinConnect;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services.Payments;

public sealed class CashCollectionService(IUnitOfWork unitOfWork)
{
    public Task<PaymentDTO> RecordAsync(Guid paymentId, CashCollectionRequest request, CancellationToken cancellationToken)
        => unitOfWork.ExecuteWithTransactionLockAsync(paymentId, async ct =>
        {
            var actorId = CurrentUser.GetUserId()
                ?? throw new InvalidOperationException("Unable to resolve the staff user.");
            var payment = await unitOfWork.Payment.FindByCondition(p => p.Id == paymentId, true)
                .Include(p => p.Order).ThenInclude(o => o.Delivery)
                .Include(p => p.Order).ThenInclude(o => o.OrderItems).ThenInclude(i => i.Product)
                .Include(p => p.Order).ThenInclude(o => o.OrderItems).ThenInclude(i => i.BeinConnectSubscription)
                .SingleOrDefaultAsync(ct)
                ?? throw new InvalidOperationException("Payment was not found.");
            if (payment.Provider != PaymentProvider.CashOnDelivery || payment.PaymentType != PaymentType.Cash)
                throw new InvalidOperationException("Only cash-on-delivery payments can be collected here.");
            if (payment.Order.PaymentId != payment.Id ||
                payment.Order.Status is OrderStatus.Cancelled or OrderStatus.Rejected or OrderStatus.Refunded)
                throw new InvalidOperationException("This order is not eligible for cash collection.");
            if (request.Amount != payment.Amount || string.IsNullOrWhiteSpace(request.ReceiptReference) ||
                request.ReceiptReference.Length > 200)
                throw new InvalidOperationException("Provide a receipt reference and the exact outstanding payment amount.");
            if (payment.PaymentStatus == PaymentStatus.Paid)
            {
                if (!await PaymentPaidWebhookOutbox.ExistsAsync(unitOfWork, payment.Id, ct))
                    PaymentPaidWebhookOutbox.Enqueue(unitOfWork, payment, payment.Order);
                return payment.Adapt<PaymentDTO>();
            }
            if (payment.PaymentStatus != PaymentStatus.Pending || payment.Order.Delivery?.Status != DeliveryStatus.Delivered)
                throw new InvalidOperationException("Cash collection can be recorded only for a delivered order with a pending payment.");

            var now = DateTime.UtcNow;
            payment.PaymentStatus = PaymentStatus.Paid;
            payment.UpdatedAt = now;
            payment.Order.PaymentStatus = PaymentStatus.Paid;
            payment.Order.UpdatedAt = now;
            unitOfWork.Payment.Update(payment);
            unitOfWork.Order.Update(payment.Order);

            // This is the "order is actually paid" moment for cash-on-delivery - the parallel to
            // PaymentGatewayService.ApplyResultAsync's paid-result handling for gateway payments.
            foreach (var subscription in BeinConnectSubscriptionFactory.BuildMissingForPaidOrder(payment.Order))
                unitOfWork.BeinConnectSubscription.Create(subscription);
            PaymentPaidWebhookOutbox.Enqueue(unitOfWork, payment, payment.Order);
            unitOfWork.PaymentTransaction.Create(new PaymentTransaction
            {
                Id = Guid.NewGuid(), CreatedAt = now, OrderId = payment.OrderId,
                Provider = PaymentProvider.CashOnDelivery.ToString(),
                ProviderReference = payment.ProviderReference,
                TransactionId = $"cash-collected:{payment.Id}",
                Status = PaymentTransactionStatus.Succeeded,
                Amount = payment.Amount, Currency = payment.Currency,
                RequestPayload = JsonSerializer.Serialize(new
                {
                    RecordedBy = actorId, ReceiptReference = request.ReceiptReference.Trim(),
                    PaymentId = payment.Id, CollectedAt = now
                })
            });
            return payment.Adapt<PaymentDTO>();
        }, cancellationToken);
}
