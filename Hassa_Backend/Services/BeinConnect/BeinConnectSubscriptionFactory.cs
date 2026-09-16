using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Services.BeinConnect;

/// <summary>
/// Creates one pending subscription per eligible order item after confirmed payment.
/// Repeated gateway callbacks, confirmations and cash collections reuse the existing row.
/// </summary>
public static class BeinConnectSubscriptionFactory
{
    public static List<BeinConnectSubscription> BuildMissingForPaidOrder(Order order)
    {
        var now = DateTime.UtcNow;
        var subscriptions = new List<BeinConnectSubscription>();

        if (order.PaymentStatus != PaymentStatus.Paid)
            return subscriptions;

        foreach (var item in order.OrderItems)
        {
            if (item.BeinConnectSubscription is not null ||
                !IsEligible(item))
            {
                continue;
            }

            var subscription = new BeinConnectSubscription
            {
                Id = Guid.NewGuid(),
                CreatedAt = now,
                UserId = order.UserId,
                OrderItemId = item.Id
            };
            item.BeinConnectSubscription = subscription;
            subscriptions.Add(subscription);
        }

        return subscriptions;
    }

    public static bool IsEligible(OrderItem item)
        => item.Product is not null && !string.IsNullOrWhiteSpace(item.Product.PremiumPlanId) &&
           (item.Product.ProductType == ProductType.DevicePremium ||
            (item.Product.ProductType == ProductType.CardPremium && item.Product.IsSubscription));
}
