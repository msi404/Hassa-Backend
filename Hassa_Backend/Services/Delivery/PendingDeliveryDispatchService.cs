using Hassa_Backend.Data;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Services.Deliveries;

/// <summary>
/// Placeholder dispatcher used until a real delivery/courier API is integrated.
/// Records the order as awaiting delivery so the workflow (and reporting) already reflects
/// the post-approval state; swap this out for a real client once that API is chosen.
/// </summary>
public sealed class PendingDeliveryDispatchService(AppData context, ILogger<PendingDeliveryDispatchService> logger)
    : IDeliveryDispatchService
{
    public async Task<Delivery> DispatchAsync(Order order, CancellationToken cancellationToken = default)
    {
        var delivery = new Delivery
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            Status = DeliveryStatus.Pending,
            Provider = null,
            Notes = "Delivery provider not yet integrated; order is queued for manual/future dispatch."
        };

        context.Deliveries.Add(delivery);
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Order {OrderId} approved; queued placeholder delivery {DeliveryId}", order.Id, delivery.Id);

        return delivery;
    }
}
