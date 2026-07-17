using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public interface INojoomFulfillmentService
{
    Task FulfillOrderAsync(Guid orderId, CancellationToken cancellationToken = default);
}

public sealed class NojoomFulfillmentService(
    IUnitOfWork unitOfWork,
    INojoomService nojoomService,
    ILogger<NojoomFulfillmentService> logger) : INojoomFulfillmentService
{
    public async Task FulfillOrderAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        var order = await unitOfWork.Order
            .FindByCondition(o => o.Id == orderId, trackChanges: true)
            .Include(o => o.OrderItems)
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(cancellationToken);

        if (order is null)
        {
            logger.LogWarning("Nojoom fulfillment skipped: order {OrderId} not found.", orderId);
            return;
        }

        var nojoomItems = order.OrderItems
            .Where(i => i.Product is not null
                        && i.Product.Source == ProductSource.Nojoom
                        && i.Status != OrderStatus.Delivered)
            .ToList();

        if (nojoomItems.Count == 0)
            return;

        foreach (var item in nojoomItems)
            await FulfillItemAsync(item, orderId, cancellationToken);

        var allDelivered = order.OrderItems
            .Where(i => i.Product is not null && i.Product.Source == ProductSource.Nojoom)
            .All(i => i.Status == OrderStatus.Delivered);

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            foreach (var item in nojoomItems)
                unitOfWork.OrderItem.Update(item);

            if (allDelivered)
            {
                order.Status = OrderStatus.Delivered;
                unitOfWork.Order.Update(order);
            }

            return Task.CompletedTask;
        }, cancellationToken);
    }

    private async Task FulfillItemAsync(OrderItem item, Guid orderId, CancellationToken cancellationToken)
    {
        var companyCardTypeId = item.Product.ApiProductId.ToString();

        try
        {
            var hold = await nojoomService.HoldCardAsync(companyCardTypeId, cancellationToken);
            if (!hold.IsSuccess || string.IsNullOrWhiteSpace(hold.HoldId))
            {
                item.FulfillmentError = $"Hold failed for product {companyCardTypeId}: {hold.RawJson}";
                item.Status = OrderStatus.Rejected;
                return;
            }

            item.HoldId = hold.HoldId;

            var purchase = await nojoomService.PurchaseCardAsync(hold.HoldId, cancellationToken);
            if (!purchase.IsSuccess)
            {
                item.FulfillmentError = $"Purchase failed for hold {hold.HoldId}: {purchase.RawJson}";
                item.Status = OrderStatus.Rejected;
                return;
            }

            item.CardCode = purchase.CardCode;
            item.CardId = purchase.CardId;
            item.CardStatus = purchase.CardStatus;
            item.ReceivedDate = purchase.ReceivedDate;
            item.ProductionType = purchase.ProductionType;
            item.HoldId = purchase.HoldId ?? item.HoldId;
            item.DeliveredAt = DateTime.UtcNow;
            item.FulfillmentError = null;
            item.Status = OrderStatus.Delivered;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Nojoom fulfillment error for order {OrderId}, item {ItemId}.", orderId, item.Id);
            item.FulfillmentError = ex.Message;
            item.Status = OrderStatus.Rejected;
        }
    }
}
