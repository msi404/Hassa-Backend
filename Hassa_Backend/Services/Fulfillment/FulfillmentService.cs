using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.LikeCard;
using Hassa_Backend.Services.LikeCard;
using Hassa_Backend.Services.Payments;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services.Fulfillment;

public sealed class FulfillmentService(
    IUnitOfWork unitOfWork,
    IPaymentGatewayFactory gatewayFactory,
    ILikeCardService likeCardService,
    ILogger<FulfillmentService> logger) : IFulfillmentService
{
    private const int MaxSerialPolls = 5;
    private static readonly TimeSpan PollDelay = TimeSpan.FromSeconds(1);

    public async Task<FulfillmentResponse> ConfirmAndFulfillAsync(Guid paymentId, CancellationToken cancellationToken = default)
    {
        var userId = CurrentUser.GetUserId()
            ?? throw new InvalidOperationException("Unable to resolve the current user.");

        var payment = await unitOfWork.Payment
            .FindByCondition(p => p.Id == paymentId, trackChanges: true)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Payment was not found.");

        var order = await unitOfWork.Order
            .FindByCondition(o => o.Id == payment.OrderId, trackChanges: true)
            .Include(o => o.OrderItems)
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("The order for this payment was not found.");

        if (order.UserId != userId)
            throw new InvalidOperationException("This payment does not belong to the current user.");

        var verification = await gatewayFactory.Resolve(payment.Provider)
            .VerifyAsync(payment.ProviderReference, cancellationToken);

        if (verification.Status != PaymentStatus.Paid)
        {
            await unitOfWork.ExecuteInTransactionAsync(_ =>
            {
                payment.PaymentStatus = verification.Status;
                payment.UpdatedAt = DateTime.UtcNow;
                unitOfWork.Payment.Update(payment);
                return Task.CompletedTask;
            }, cancellationToken);

            return new FulfillmentResponse
            {
                Order = order.Adapt<OrderDTO>(),
                PaymentStatus = verification.Status,
                Fulfilled = false,
                Error = "Payment is not completed."
            };
        }

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            payment.PaymentStatus = PaymentStatus.Paid;
            payment.UpdatedAt = DateTime.UtcNow;
            unitOfWork.Payment.Update(payment);

            order.PaymentStatus = PaymentStatus.Paid;
            if (order.Status is OrderStatus.Draft or OrderStatus.Pending)
                order.Status = OrderStatus.Processing;
            order.UpdatedAt = DateTime.UtcNow;
            unitOfWork.Order.Update(order);
            return Task.CompletedTask;
        }, cancellationToken);

        var (issuances, issuanceError) = await IssueCardsAsync(order, cancellationToken);

        var likeCardUnits = order.OrderItems
            .Where(i => i.Product is not null && i.Product.Source == ProductSource.LikeCard)
            .Sum(i => i.Quantity);
        var fulfilled = likeCardUnits == 0 || (issuances.Count > 0 && issuances.All(c => c.Status == CardIssuanceStatus.Issued));

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            order.Status = fulfilled ? OrderStatus.Delivered : OrderStatus.Processing;
            order.UpdatedAt = DateTime.UtcNow;
            unitOfWork.Order.Update(order);
            return Task.CompletedTask;
        }, cancellationToken);

        var names = order.OrderItems.ToDictionary(i => i.Id, i => i.Name);

        var error = fulfilled
            ? null
            : issuanceError
              ?? "Some cards are still being issued. Try confirming again shortly.";

        return new FulfillmentResponse
        {
            Order = order.Adapt<OrderDTO>(),
            PaymentStatus = PaymentStatus.Paid,
            Fulfilled = fulfilled,
            Error = error,
            Cards = issuances.Select(c => new IssuedCardDTO
            {
                OrderItemId = c.OrderItemId,
                ApiProductId = c.ApiProductId,
                ProductName = names.GetValueOrDefault(c.OrderItemId, string.Empty),
                SerialCode = DecryptForDisplay(c),
                ValidTo = c.ValidTo,
                Status = c.Status
            }).ToList()
        };
    }

    public async Task<IReadOnlyList<IssuedCardSummaryDTO>> GetCardsForOrderAsync(
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        var order = await GetOwnedOrderAsync(orderId, cancellationToken);

        var issuances = await unitOfWork.CardIssuance
            .FindByCondition(c => c.OrderId == order.Id, trackChanges: false)
            .ToListAsync(cancellationToken);

        var names = order.OrderItems.ToDictionary(i => i.Id, i => i.Name);

        return issuances.Select(c => new IssuedCardSummaryDTO
        {
            CardId = c.Id,
            OrderItemId = c.OrderItemId,
            ApiProductId = c.ApiProductId,
            ProductName = names.GetValueOrDefault(c.OrderItemId, string.Empty),
            ValidTo = c.ValidTo,
            Status = c.Status
        }).ToList();
    }

    public async Task<IssuedCardDTO> RevealCardAsync(
        Guid orderId,
        Guid cardIssuanceId,
        CancellationToken cancellationToken = default)
    {
        var order = await GetOwnedOrderAsync(orderId, cancellationToken);

        var issuance = await unitOfWork.CardIssuance
            .FindByCondition(c => c.Id == cardIssuanceId && c.OrderId == order.Id, trackChanges: false)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Card was not found.");

        var name = order.OrderItems.FirstOrDefault(i => i.Id == issuance.OrderItemId)?.Name ?? string.Empty;

        return new IssuedCardDTO
        {
            OrderItemId = issuance.OrderItemId,
            ApiProductId = issuance.ApiProductId,
            ProductName = name,
            SerialCode = DecryptForDisplay(issuance),
            ValidTo = issuance.ValidTo,
            Status = issuance.Status
        };
    }

    private async Task<Order> GetOwnedOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetUserId()
            ?? throw new InvalidOperationException("Unable to resolve the current user.");

        // Same "not found" message regardless of whether the order truly doesn't exist or just
        // isn't the caller's - an authenticated user shouldn't be able to tell those apart.
        return await unitOfWork.Order
            .FindByCondition(o => o.Id == orderId && o.UserId == userId, trackChanges: false)
            .Include(o => o.OrderItems)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Order was not found.");
    }

    /// Decrypts the provider's serial for display without ever persisting the plaintext.
    private string DecryptForDisplay(CardIssuance issuance)
    {
        if (issuance.Status != CardIssuanceStatus.Issued || string.IsNullOrWhiteSpace(issuance.EncryptedSerial))
            return string.Empty;

        try
        {
            return likeCardService.DecryptSerial(issuance.EncryptedSerial);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to decrypt LikeCard serial for issuance {IssuanceId}", issuance.Id);
            return string.Empty;
        }
    }

    private async Task<(List<CardIssuance> Rows, string? Error)> IssueCardsAsync(Order order, CancellationToken cancellationToken)
    {
        var likeCardItems = order.OrderItems
            .Where(i => i.Product is not null && i.Product.Source == ProductSource.LikeCard)
            .ToList();

        if (likeCardItems.Count == 0)
            return ([], null);

        var existing = await unitOfWork.CardIssuance
            .FindByCondition(c => c.OrderId == order.Id, trackChanges: true)
            .ToListAsync(cancellationToken);

        string bulkOrderId;

        if (existing.Count == 0)
        {
            var requests = likeCardItems.Select(i =>
                new LikeCardOrderItemRequest(i.Product.ApiProductId, i.Quantity, i.Id.ToString()));

            LikeCardBulkOrderResult bulk;
            try
            {
                bulk = await likeCardService.CreateBulkOrderAsync(order.OrderNumber, requests, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "LikeCard bulk order failed for order {OrderNumber}", order.OrderNumber);
                return ([], $"LikeCard issuance failed: {ex.Message}");
            }

            if (!bulk.IsSuccess || string.IsNullOrWhiteSpace(bulk.BulkOrderId))
            {
                logger.LogError("LikeCard bulk order returned no id for order {OrderNumber}", order.OrderNumber);
                return ([], "LikeCard did not accept the order (no bulk order id returned).");
            }

            bulkOrderId = bulk.BulkOrderId;

            foreach (var item in likeCardItems)
                for (var n = 0; n < item.Quantity; n++)
                    existing.Add(new CardIssuance
                    {
                        Id = Guid.NewGuid(),
                        CreatedAt = DateTime.UtcNow,
                        OrderId = order.Id,
                        OrderItemId = item.Id,
                        ProductId = item.ProductId,
                        ApiProductId = item.Product.ApiProductId,
                        BulkOrderId = bulkOrderId,
                        ReferenceId = order.OrderNumber,
                        Status = CardIssuanceStatus.Pending
                    });

            await unitOfWork.ExecuteInTransactionAsync(_ =>
            {
                foreach (var row in existing)
                    unitOfWork.CardIssuance.Create(row);
                return Task.CompletedTask;
            }, cancellationToken);
        }
        else
        {
            bulkOrderId = existing[0].BulkOrderId;
        }

        if (existing.All(c => c.Status == CardIssuanceStatus.Issued))
            return (existing, null);

        var fillError = await FillSerialsAsync(existing, bulkOrderId, cancellationToken);
        return (existing, fillError);
    }

    private async Task<string?> FillSerialsAsync(List<CardIssuance> rows, string bulkOrderId, CancellationToken cancellationToken)
    {
        LikeCardBulkOrderDetailsResult? details = null;
        string? lastError = null;

        for (var attempt = 0; attempt < MaxSerialPolls; attempt++)
        {
            try
            {
                details = await likeCardService.GetBulkOrderAsync(bulkOrderId, cancellationToken);
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
                logger.LogWarning(ex, "LikeCard get_bulk_order failed for {BulkOrderId} (attempt {Attempt})", bulkOrderId, attempt + 1);
            }

            if (details is not null && details.IsSuccess && details.Orders.Any(o => o.Serials.Count > 0))
                break;

            if (attempt < MaxSerialPolls - 1)
                await Task.Delay(PollDelay, cancellationToken);
        }

        if (details is null || !details.IsSuccess)
            return lastError is null
                ? "Cards were ordered but serials are not ready yet."
                : $"Could not retrieve issued cards: {lastError}";

        foreach (var detail in details.Orders)
        {
            var pending = rows
                .Where(r => r.ApiProductId == detail.ProductId && r.Status == CardIssuanceStatus.Pending)
                .ToList();

            for (var i = 0; i < detail.Serials.Count && i < pending.Count; i++)
            {
                var serial = detail.Serials[i];
                var row = pending[i];
                row.EncryptedSerial = serial.SerialCode;
                row.ValidTo = serial.ValidTo;
                try
                {
                    // Decrypted here only to confirm the serial is actually redeemable before
                    // marking it Issued - the plaintext itself is never persisted (see
                    // DecryptForDisplay, which re-derives it on demand from EncryptedSerial).
                    likeCardService.DecryptSerial(serial.SerialCode);
                    row.Status = CardIssuanceStatus.Issued;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed to decrypt LikeCard serial for issuance {IssuanceId}", row.Id);
                    row.Status = CardIssuanceStatus.Failed;
                }
                row.UpdatedAt = DateTime.UtcNow;
            }
        }

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            foreach (var row in rows)
                unitOfWork.CardIssuance.Update(row);
            return Task.CompletedTask;
        }, cancellationToken);

        var stillPending = rows.Any(r => r.Status == CardIssuanceStatus.Pending);
        return stillPending ? "Some cards are still being issued. Try confirming again shortly." : null;
    }
}
