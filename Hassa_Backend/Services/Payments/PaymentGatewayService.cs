using System.Text.Json;
using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.Payments;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services.Payments;

public interface IPaymentGatewayService
{
    Task<PaymentInitiationResponse> InitiatePaymentAsync(Guid orderId, PaymentProvider provider, bool appChannel = false, CancellationToken cancellationToken = default);
    Task<PaymentVerificationResult> VerifyPaymentAsync(Guid paymentId, CancellationToken cancellationToken = default);
    Task<PaymentVerificationResult> HandleCallbackAsync(PaymentProvider provider, PaymentCallbackData data, CancellationToken cancellationToken = default);

    /// Re-checks provider status for payments stuck in Pending, for gateways (like QiCard) whose
    /// webhook may be missed or delayed. Only considers payments in the [minAge, maxAge) age window.
    Task<int> ReconcilePendingPaymentsAsync(TimeSpan minAge, TimeSpan maxAge, CancellationToken cancellationToken = default);
}

public sealed class PaymentGatewayService(
    IUnitOfWork unitOfWork,
    IPaymentGatewayFactory gatewayFactory,
    IUserPaymentMethodService userPaymentMethodService) : IPaymentGatewayService
{
    public async Task<PaymentInitiationResponse> InitiatePaymentAsync(
        Guid orderId,
        PaymentProvider provider,
        bool appChannel = false,
        CancellationToken cancellationToken = default)
    {
        var order = await unitOfWork.Order
            .FindByCondition(o => o.Id == orderId, trackChanges: true)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException($"Order '{orderId}' was not found.");

        EnsureCurrentUserOwns(order.UserId);

        var gateway = gatewayFactory.Resolve(provider);

        var request = new InitiatePaymentRequest
        {
            OrderId = order.Id,
            OrderReference = string.IsNullOrWhiteSpace(order.OrderNumber) ? order.Id.ToString() : order.OrderNumber,
            Amount = order.TotalAmount,
            Currency = "IQD",
            AppChannel = appChannel
        };

        var result = await gateway.InitiateAsync(request, cancellationToken);

        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            OrderId = order.Id,
            Provider = provider,
            Gateway = provider.ToString(),
            Amount = order.TotalAmount,
            Currency = "IQD",
            ProviderReference = result.ProviderReference,
            PaymentId = result.ProviderReference,
            RedirectUrl = result.RedirectUrl,
            PaymentStatus = result.Status,
            GatewayResponse = result.RawResponse,
            ErrorMessage = result.Error ?? string.Empty
        };

        var transaction = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            OrderId = order.Id,
            Provider = provider.ToString(),
            TransactionId = string.IsNullOrWhiteSpace(result.ProviderReference) ? payment.Id.ToString() : result.ProviderReference,
            ProviderReference = result.ProviderReference,
            Status = result.Status == PaymentStatus.Failed
                ? PaymentTransactionStatus.Failed
                : PaymentTransactionStatus.Initiated,
            Amount = order.TotalAmount,
            Currency = "IQD",
            RequestPayload = JsonSerializer.Serialize(request),
            ResponsePayload = result.RawResponse,
            FailureReason = result.Error
        };

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            unitOfWork.Payment.Create(payment);
            unitOfWork.PaymentTransaction.Create(transaction);
            order.PaymentId = payment.Id;
            order.PaymentStatus = result.Status;
            order.UpdatedAt = DateTime.UtcNow;
            unitOfWork.Order.Update(order);
            return Task.CompletedTask;
        }, cancellationToken);

        return new PaymentInitiationResponse
        {
            PaymentId = payment.Id,
            ProviderReference = result.ProviderReference,
            RedirectUrl = result.RedirectUrl,
            Status = result.Status,
            Error = result.Error,
            ProviderStatusCode = result.ProviderStatusCode,
            ProviderErrorCode = result.ProviderErrorCode
        };
    }

    public async Task<PaymentVerificationResult> VerifyPaymentAsync(Guid paymentId, CancellationToken cancellationToken = default)
    {
        var payment = await unitOfWork.Payment
            .FindByCondition(p => p.Id == paymentId, trackChanges: true)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException($"Payment '{paymentId}' was not found.");

        var order = await unitOfWork.Order
            .FindByCondition(o => o.Id == payment.OrderId, trackChanges: false)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException($"Order '{payment.OrderId}' was not found.");

        EnsureCurrentUserOwns(order.UserId);

        var gateway = gatewayFactory.Resolve(payment.Provider);
        var result = await gateway.VerifyAsync(payment.ProviderReference, cancellationToken);

        await ApplyResultAsync(payment, result, cancellationToken);
        return result;
    }

    public async Task<PaymentVerificationResult> HandleCallbackAsync(
        PaymentProvider provider,
        PaymentCallbackData data,
        CancellationToken cancellationToken = default)
    {
        var gateway = gatewayFactory.Resolve(provider);
        var result = await gateway.HandleCallbackAsync(data, cancellationToken);

        if (string.IsNullOrWhiteSpace(result.ProviderReference))
            return result;

        var payment = await unitOfWork.Payment
            .FindByCondition(p => p.Provider == provider && p.ProviderReference == result.ProviderReference, trackChanges: true)
            .FirstOrDefaultAsync(cancellationToken);

        if (payment is not null)
            await ApplyResultAsync(payment, result, cancellationToken);

        return result;
    }

    public async Task<int> ReconcilePendingPaymentsAsync(TimeSpan minAge, TimeSpan maxAge, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var newestEligible = now - minAge;
        var oldestEligible = now - maxAge;

        var pending = await unitOfWork.Payment
            .FindByCondition(p =>
                p.PaymentStatus == PaymentStatus.Pending
                && p.ProviderReference != ""
                && p.CreatedAt <= newestEligible
                && p.CreatedAt >= oldestEligible,
                trackChanges: true)
            .ToListAsync(cancellationToken);

        var updated = 0;
        foreach (var payment in pending)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var gateway = gatewayFactory.Resolve(payment.Provider);
            var result = await gateway.VerifyAsync(payment.ProviderReference, cancellationToken);

            if (result.Status == PaymentStatus.Pending)
                continue;

            await ApplyResultAsync(payment, result, cancellationToken);
            updated++;
        }

        return updated;
    }

    private async Task ApplyResultAsync(Payment payment, PaymentVerificationResult result, CancellationToken cancellationToken)
    {
        // Gateway callbacks and customer retries can deliver the same state more
        // than once. The payment row already represents that state, so recording
        // another transaction would make the ledger misleading.
        if (payment.PaymentStatus == result.Status)
            return;

        var order = await unitOfWork.Order
            .FindByCondition(o => o.Id == payment.OrderId, trackChanges: true)
            .FirstOrDefaultAsync(cancellationToken);

        var transaction = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            OrderId = payment.OrderId,
            Provider = payment.Provider.ToString(),
            TransactionId = string.IsNullOrWhiteSpace(result.ProviderReference)
                ? (string.IsNullOrWhiteSpace(payment.ProviderReference) ? payment.Id.ToString() : payment.ProviderReference)
                : result.ProviderReference,
            ProviderReference = string.IsNullOrWhiteSpace(result.ProviderReference) ? payment.ProviderReference : result.ProviderReference,
            Status = MapStatus(result.Status),
            Amount = payment.Amount,
            Currency = payment.Currency,
            ResponsePayload = result.RawResponse,
            FailureReason = result.Error
        };

        await unitOfWork.ExecuteInTransactionAsync(async _ =>
        {
            payment.PaymentStatus = result.Status;
            payment.GatewayResponse = result.RawResponse;
            payment.ErrorMessage = result.Error ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(result.ProviderReference))
            {
                payment.ProviderReference = result.ProviderReference;
                payment.PaymentId = result.ProviderReference;
            }
            payment.UpdatedAt = DateTime.UtcNow;
            unitOfWork.Payment.Update(payment);
            unitOfWork.PaymentTransaction.Create(transaction);

            if (order is not null)
            {
                order.PaymentStatus = result.Status;
                order.Status = result.Status switch
                {
                    PaymentStatus.Paid => OrderStatus.Confirmed,
                    PaymentStatus.Failed => OrderStatus.Rejected,
                    PaymentStatus.Refunded => OrderStatus.Refunded,
                    _ => order.Status
                };
                order.UpdatedAt = DateTime.UtcNow;
                unitOfWork.Order.Update(order);

                // Metadata-only: this only records what card was used for display later
                // ("Visa •••• 1234") - it does not enable charging without a redirect.
                if (result.Status == PaymentStatus.Paid)
                {
                    await userPaymentMethodService.UpsertFromPaymentAsync(
                        order.UserId,
                        payment.Provider,
                        result.CardLastFour,
                        result.CardBrand,
                        cancellationToken);
                }
            }
        }, cancellationToken);
    }

    private static PaymentTransactionStatus MapStatus(PaymentStatus status) => status switch
    {
        PaymentStatus.Paid => PaymentTransactionStatus.Succeeded,
        PaymentStatus.Failed => PaymentTransactionStatus.Failed,
        PaymentStatus.Refunded => PaymentTransactionStatus.Refunded,
        _ => PaymentTransactionStatus.Pending
    };

    private static void EnsureCurrentUserOwns(Guid orderUserId)
    {
        var currentUserId = CurrentUser.GetUserId()
            ?? throw new UnauthorizedAccessException("Unable to resolve the current user.");

        if (orderUserId != currentUserId)
            throw new UnauthorizedAccessException("This payment does not belong to the current user.");
    }
}
