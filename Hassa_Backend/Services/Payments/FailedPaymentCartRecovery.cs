using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services.Payments;

internal static class FailedPaymentCartRecovery
{
    internal static bool CanRestore(Order order) =>
        order.Status is OrderStatus.Draft or OrderStatus.Pending or OrderStatus.Rejected &&
        order.PaymentStatus is not (PaymentStatus.Paid or PaymentStatus.Refunded) &&
        order.DeliveryId is null;

    internal static void Restore(Order order)
    {
        order.Status = OrderStatus.Draft;
        order.PaymentStatus = PaymentStatus.Pending;
        order.PaymentId = null;
        order.Payment = null;
        order.UpdatedAt = DateTime.UtcNow;
    }

    // Repair carts left locked by an earlier failed attempt, including records created before
    // failure callbacks restored the draft. Check the linked payment under the same order lock
    // as checkout, so a failure from an older attempt cannot unlock a newer attempt.
    internal static Task<bool> TryRestoreAsync(IUnitOfWork unitOfWork, Guid orderId, CancellationToken cancellationToken)
        => unitOfWork.ExecuteWithTransactionLockAsync(orderId, async ct =>
        {
            var canRestore = await unitOfWork.Order
                .FindByCondition(o => o.Id == orderId &&
                    (o.Status == OrderStatus.Draft || o.Status == OrderStatus.Pending || o.Status == OrderStatus.Rejected) &&
                    o.PaymentStatus != PaymentStatus.Paid && o.PaymentStatus != PaymentStatus.Refunded &&
                    o.DeliveryId == null && o.Payment != null &&
                    o.Payment.Provider != PaymentProvider.CashOnDelivery &&
                    o.Payment.PaymentStatus == PaymentStatus.Failed, trackChanges: false)
                .AnyAsync(ct);
            if (!canRestore)
                return false;

            var order = await unitOfWork.Order
                .FindByCondition(o => o.Id == orderId, trackChanges: true)
                .SingleAsync(ct);
            Restore(order);
            unitOfWork.Order.Update(order);
            return true;
        }, cancellationToken);
}
