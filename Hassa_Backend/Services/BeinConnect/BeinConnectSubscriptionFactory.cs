using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Services.BeinConnect;

/// <summary>
/// Creates the placeholder BeinConnectSubscription row for a DevicePremium order item the moment
/// its order is actually paid - whether that happens through a payment gateway
/// (PaymentGatewayService.ApplyResultAsync) or through cash-on-delivery collection
/// (CashCollectionService.RecordAsync). The row only carries Id/UserId/OrderItemId - its existence
/// is what FulfillmentService and BeinConnectService use to know the item is eligible for
/// activation. Activation itself only ever edits this row (BeinConnectService.ActivateCoreAsync) -
/// it never creates a second one.
/// </summary>
public static class BeinConnectSubscriptionFactory
{
    public static List<BeinConnectSubscription> BuildMissingForDevicePremium(Order order)
    {
        var now = DateTime.UtcNow;
        var subscriptions = new List<BeinConnectSubscription>();

        foreach (var item in order.OrderItems)
        {
            if (item.BeinConnectSubscription is not null ||
                item.Product.ProductType != ProductType.DevicePremium ||
                string.IsNullOrWhiteSpace(item.Product.PremiumPlanId))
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
}
