using Hassa_Backend.Integrations;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Interfaces;
using Mapster;

namespace Hassa_Backend.Services;

public sealed class CheckoutService(
    IUnitOfWork unitOfWork,
    IProviderClientFactory providerClientFactory,
    ILogger<CheckoutService> logger) : ICheckoutService
{
    public async Task<CheckoutResponse> CheckoutAsync(Guid userId, CheckoutRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Items is null || request.Items.Count == 0)
            throw new InvalidOperationException("A checkout request must contain at least one item.");

        var order = await CreateOrderAsync(userId, request, cancellationToken);

        var fulfillment = await FulfillAsync(order, cancellationToken);

        await FinalizeAsync(order, fulfillment.Succeeded, cancellationToken);

        return new CheckoutResponse
        {
            Order = order.Adapt<OrderDTO>(),
            PaymentStatus = order.PaymentStatus,
            FulfilledItems = fulfillment.Items,
            FulfillmentSucceeded = fulfillment.Succeeded,
            FulfillmentError = fulfillment.Error
        };
    }

    private async Task<Order> CreateOrderAsync(Guid userId, CheckoutRequest request, CancellationToken cancellationToken)
    {
        var order = new Order
        {
            Id = Guid.NewGuid(),
            OrderNumber = GenerateOrderNumber(),
            UserId = userId,
            Currency = request.Currency,
            Status = OrderStatus.Pending,
            PaymentStatus = PaymentStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        foreach (var line in request.Items)
        {
            var client = providerClientFactory.Resolve(line.ServiceCode);

            var quote = await client.GetQuoteAsync(new ProviderQuoteRequest(
                line.ServiceCode,
                line.ItemType,
                line.ExternalItemId,
                line.Name,
                line.Quantity,
                line.UnitPrice,
                line.DiscountAmount,
                line.TaxAmount,
                request.Currency), cancellationToken);

            if (!quote.IsSuccess)
                throw new InvalidOperationException($"Pricing failed for item {line.ExternalItemId}: {quote.Error}");

            order.OrderItems.Add(new OrderItem(
                line.ServiceCode,
                line.ItemType,
                line.ExternalItemId,
                quote.Name,
                line.Quantity,
                quote.UnitPrice,
                quote.DiscountAmount,
                quote.TaxAmount,
                quote.Currency));
        }

        order.RecalculateTotals();

        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            PaymentType = request.PaymentType,
            PaymentStatus = PaymentStatus.Paid,
            Gateway = string.IsNullOrWhiteSpace(request.Gateway) ? "internal" : request.Gateway,
            PaymentId = Guid.NewGuid().ToString("N"),
            Amount = order.TotalAmount,
            Currency = order.Currency,
            CreatedAt = DateTime.UtcNow
        };

        var transaction = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            Provider = payment.Gateway,
            TransactionId = payment.PaymentId,
            Status = PaymentTransactionStatus.Succeeded,
            Amount = order.TotalAmount,
            Currency = order.Currency,
            CreatedAt = DateTime.UtcNow
        };

        order.Status = OrderStatus.Confirmed;
        order.PaymentStatus = PaymentStatus.Paid;
        order.PaymentTransactions.Add(transaction);

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            unitOfWork.Order.Create(order);
            unitOfWork.Payment.Create(payment);
            return Task.CompletedTask;
        }, cancellationToken);

        return order;
    }

    private async Task<(bool Succeeded, List<FulfilledItemResponse> Items, string? Error)> FulfillAsync(
        Order order, CancellationToken cancellationToken)
    {
        var fulfilled = new List<FulfilledItemResponse>();

        foreach (var item in order.OrderItems)
        {
            IProviderClient client;
            try
            {
                client = providerClientFactory.Resolve(item.ServiceCode);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "No provider client for service {ServiceCode} on order {OrderId}.", item.ServiceCode, order.Id);
                return (false, fulfilled, ex.Message);
            }

            var result = await client.FulfillAsync(
                new ProviderFulfillmentRequest(item.ServiceCode, item.ExternalItemId, item.Quantity),
                cancellationToken);

            if (!result.IsSuccess)
                return (false, fulfilled, result.Error);

            fulfilled.AddRange(result.Items.Select(i => new FulfilledItemResponse
            {
                ExternalItemId = i.ExternalItemId,
                Code = i.Code,
                Reference = i.Reference,
                Status = i.Status
            }));
        }

        return (true, fulfilled, null);
    }

    private async Task FinalizeAsync(Order order, bool fulfillmentSucceeded, CancellationToken cancellationToken)
    {
        order.Status = fulfillmentSucceeded ? OrderStatus.Delivered : OrderStatus.Processing;
        order.UpdatedAt = DateTime.UtcNow;

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            unitOfWork.Order.Update(order);
            return Task.CompletedTask;
        }, cancellationToken);
    }

    private static string GenerateOrderNumber()
        => $"ORD-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
}
