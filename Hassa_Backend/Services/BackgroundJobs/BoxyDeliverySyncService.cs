using Hassa_Backend.Data;
using Hassa_Backend.Models.Boxy;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Deliveries;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Hassa_Backend.Services.BackgroundJobs;

/// <summary>
/// Polls active Boxy orders so delivery and order statuses stay current when a webhook is absent
/// or delayed. Terminal local deliveries are excluded from subsequent runs.
/// </summary>
public sealed class BoxyDeliverySyncService(
    IServiceScopeFactory scopeFactory,
    IOptions<BoxyDeliverySyncOptions> options,
    ILogger<BoxyDeliverySyncService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(Math.Max(1, options.Value.IntervalMinutes));
        using var timer = new PeriodicTimer(interval);

        do
        {
            try
            {
                await SyncOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Boxy delivery sync run failed.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task SyncOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppData>();
        var boxyClient = scope.ServiceProvider.GetRequiredService<IBoxyClient>();
        var batchSize = Math.Clamp(options.Value.MaxDeliveriesPerRun, 1, 500);

        // UpdatedAt doubles as the last successful polling time for active deliveries, giving
        // every record a turn when the active set is larger than the configured batch size.
        var deliveries = await context.Deliveries
            .Where(delivery =>
                delivery.Provider == "Boxy" &&
                delivery.ExternalReference != null &&
                delivery.ExternalReference != "" &&
                delivery.Status != DeliveryStatus.Delivered &&
                delivery.Status != DeliveryStatus.Failed)
            .OrderBy(delivery => delivery.UpdatedAt ?? delivery.CreatedAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (deliveries.Count == 0)
            return;

        var deliveryIds = deliveries.Select(delivery => delivery.Id).ToList();
        var ordersByDeliveryId = await context.Orders
            .Where(order => order.DeliveryId.HasValue && deliveryIds.Contains(order.DeliveryId.Value))
            .ToDictionaryAsync(order => order.DeliveryId!.Value, cancellationToken);

        var checkedCount = 0;
        var changedCount = 0;

        foreach (var delivery in deliveries)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var snapshot = await boxyClient.GetOrderAsync(delivery.ExternalReference!, cancellationToken);
                var providerStatus = snapshot.Status.Slug ?? snapshot.Status.Title;
                var newStatus = MapDeliveryStatus(providerStatus, delivery.Status);
                var newNotes = BuildNotes(snapshot);
                var changed = delivery.Status != newStatus ||
                              !string.Equals(delivery.Notes, newNotes, StringComparison.Ordinal);
                var now = DateTime.UtcNow;

                delivery.Status = newStatus;
                delivery.Notes = newNotes;
                delivery.UpdatedAt = now;

                if (newStatus == DeliveryStatus.Dispatched && delivery.DispatchedAt is null)
                    delivery.DispatchedAt = now;
                if (newStatus == DeliveryStatus.Delivered && delivery.DeliveredAt is null)
                    delivery.DeliveredAt = snapshot.UpdatedAt?.UtcDateTime ?? now;

                if (ordersByDeliveryId.TryGetValue(delivery.Id, out var order) &&
                    !IsProtectedTerminalOrder(order.Status))
                {
                    var newOrderStatus = MapOrderStatus(newStatus, order.Status);
                    if (order.Status != newOrderStatus)
                    {
                        order.Status = newOrderStatus;
                        order.UpdatedAt = now;
                        changed = true;
                    }
                }

                checkedCount++;
                if (changed)
                {
                    changedCount++;
                    logger.LogInformation(
                        "Boxy delivery {DeliveryId} ({BoxyOrderUid}) is now {ProviderStatus}; local status {DeliveryStatus}.",
                        delivery.Id,
                        delivery.ExternalReference,
                        providerStatus,
                        newStatus);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogWarning(
                    ex,
                    "Failed to refresh Boxy delivery {DeliveryId} ({BoxyOrderUid}).",
                    delivery.Id,
                    delivery.ExternalReference);
            }
        }

        if (context.ChangeTracker.HasChanges())
            await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Boxy delivery sync: checked {Checked}, updated {Updated}, selected {Selected}.",
            checkedCount,
            changedCount,
            deliveries.Count);
    }

    private static DeliveryStatus MapDeliveryStatus(string? providerStatus, DeliveryStatus currentStatus) =>
        providerStatus?.Trim().ToLowerInvariant() switch
        {
            "new" => DeliveryStatus.Pending,
            "delivered" => DeliveryStatus.Delivered,
            "failed" or "cancelled" or "canceled" or "rejected" or "returned" or
                "partially-returned" => DeliveryStatus.Failed,
            "scheduled" or "collecting" or "collected" or "in-transit" or "on-hold" or
                "out-for-delivery" or "partially-delivered" or "returned-warehouse" or
                "returning-origin" or "postponed" => DeliveryStatus.Dispatched,
            _ => currentStatus
        };

    private static OrderStatus MapOrderStatus(DeliveryStatus deliveryStatus, OrderStatus currentStatus) =>
        deliveryStatus switch
        {
            DeliveryStatus.Pending => OrderStatus.Processing,
            DeliveryStatus.Dispatched => OrderStatus.Sent,
            DeliveryStatus.Delivered => OrderStatus.Delivered,
            DeliveryStatus.Failed => OrderStatus.Cancelled,
            _ => currentStatus
        };

    private static bool IsProtectedTerminalOrder(OrderStatus status) =>
        status is OrderStatus.Delivered or OrderStatus.Cancelled or OrderStatus.Rejected or OrderStatus.Refunded;

    private static string BuildNotes(BoxyOrderSnapshot snapshot)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(snapshot.PlatformCode))
            parts.Add($"Boxy platform code: {snapshot.PlatformCode}");

        var status = snapshot.Status.Slug ?? snapshot.Status.Title;
        if (!string.IsNullOrWhiteSpace(status))
            parts.Add($"status: {status}");
        if (!string.IsNullOrWhiteSpace(snapshot.Status.MerchantTitle) &&
            !string.Equals(snapshot.Status.MerchantTitle, status, StringComparison.OrdinalIgnoreCase))
            parts.Add($"merchant status: {snapshot.Status.MerchantTitle}");
        if (!string.IsNullOrWhiteSpace(snapshot.TrackingPage))
            parts.Add($"tracking: {snapshot.TrackingPage}");
        if (!string.IsNullOrWhiteSpace(snapshot.ExceptionComment))
            parts.Add($"exception: {snapshot.ExceptionComment}");
        if (!string.IsNullOrWhiteSpace(snapshot.MerchantActionRequiredText))
            parts.Add($"action required: {snapshot.MerchantActionRequiredText}");
        if (snapshot.UpdatedAt.HasValue)
            parts.Add($"provider updated: {snapshot.UpdatedAt.Value.UtcDateTime:O}");

        var notes = string.Join("; ", parts);
        return notes.Length <= 1024 ? notes : notes[..1024];
    }
}
