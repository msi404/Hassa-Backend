using System.Text.Json;
using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Services.Deliveries;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services.Payments;

public interface IPaymentGatewayService
{
    Task<PaymentInitiationResponse> InitiatePaymentAsync(
        Guid orderId,
        PaymentProvider provider,
        bool appChannel = false,
        Guid? paymentMethodId = null,
        bool savePaymentMethod = false,
        CancellationToken cancellationToken = default);

    /// Starts a standalone "save this card, don't charge anything" flow. Throws
    /// InvalidOperationException when the provider doesn't support it (e.g. Tabadul).
    Task<TokenizationInitiationResponse> InitiateTokenizationAsync(
        Guid userId,
        PaymentProvider provider,
        string returnUrl,
        CancellationToken cancellationToken = default);

    Task<PaymentVerificationResult> VerifyPaymentAsync(Guid paymentId, CancellationToken cancellationToken = default);
    Task<PaymentVerificationResult> HandleCallbackAsync(PaymentProvider provider, PaymentCallbackData data, CancellationToken cancellationToken = default);

    /// Re-checks provider status for payments stuck in Pending, for gateways (like QiCard) whose
    /// webhook may be missed or delayed. Only considers payments in the [minAge, maxAge) age window.
    Task<int> ReconcilePendingPaymentsAsync(TimeSpan minAge, TimeSpan maxAge, CancellationToken cancellationToken = default);
}

public sealed class PaymentGatewayService(
    IUnitOfWork unitOfWork,
    IPaymentGatewayFactory gatewayFactory,
    IUserPaymentMethodService userPaymentMethodService,
    IDeliveryDispatchService deliveryDispatchService) : IPaymentGatewayService
{
    public async Task<PaymentInitiationResponse> InitiatePaymentAsync(
        Guid orderId,
        PaymentProvider provider,
        bool appChannel = false,
        Guid? paymentMethodId = null,
        bool savePaymentMethod = false,
        CancellationToken cancellationToken = default)
    {
        var order = await unitOfWork.Order
            .FindByCondition(o => o.Id == orderId, trackChanges: true)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException($"Order '{orderId}' was not found.");

        EnsureCurrentUserOwns(order.UserId);

        var orderReference = string.IsNullOrWhiteSpace(order.OrderNumber) ? order.Id.ToString() : order.OrderNumber;

        InitiatePaymentResult result;
        PaymentProvider effectiveProvider;
        object loggedRequest;

        if (paymentMethodId.HasValue)
        {
            // Charging a saved method: the method's own provider is authoritative, not the caller's.
            var saved = await userPaymentMethodService.GetDecryptedTokenAsync(order.UserId, paymentMethodId.Value, cancellationToken);
            effectiveProvider = saved.Provider;

            var chargeRequest = new ChargeTokenRequest
            {
                OrderId = order.Id,
                OrderReference = orderReference,
                Amount = order.TotalAmount,
                Currency = "IQD",
                Token = saved.Token,
                AppChannel = appChannel,
                UserId = order.UserId
            };

            result = await ResolveTokenizing(effectiveProvider).ChargeTokenAsync(chargeRequest, cancellationToken);

            // Never persist the decrypted token in the transaction log.
            loggedRequest = new
            {
                chargeRequest.OrderId,
                chargeRequest.OrderReference,
                chargeRequest.Amount,
                chargeRequest.Currency,
                chargeRequest.AppChannel,
                chargeRequest.UserId,
                PaymentMethodId = paymentMethodId
            };
        }
        else
        {
            effectiveProvider = provider;
            var gateway = gatewayFactory.Resolve(provider);

            var request = new InitiatePaymentRequest
            {
                OrderId = order.Id,
                OrderReference = orderReference,
                Amount = order.TotalAmount,
                Currency = "IQD",
                AppChannel = appChannel,
                SavePaymentMethod = savePaymentMethod,
                UserId = order.UserId
            };

            result = await gateway.InitiateAsync(request, cancellationToken);
            loggedRequest = request;
        }

        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            OrderId = order.Id,
            Provider = effectiveProvider,
            Gateway = effectiveProvider.ToString(),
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
            Provider = effectiveProvider.ToString(),
            TransactionId = string.IsNullOrWhiteSpace(result.ProviderReference) ? payment.Id.ToString() : result.ProviderReference,
            ProviderReference = result.ProviderReference,
            Status = result.Status == PaymentStatus.Failed
                ? PaymentTransactionStatus.Failed
                : PaymentTransactionStatus.Initiated,
            Amount = order.TotalAmount,
            Currency = "IQD",
            RequestPayload = JsonSerializer.Serialize(loggedRequest),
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

    public async Task<TokenizationInitiationResponse> InitiateTokenizationAsync(
        Guid userId,
        PaymentProvider provider,
        string returnUrl,
        CancellationToken cancellationToken = default)
    {
        EnsureCurrentUserOwns(userId);

        var gateway = ResolveTokenizing(provider);

        InitiatePaymentResult result;
        try
        {
            result = await gateway.InitiateTokenizationAsync(
                new TokenizationRequest { UserId = userId, ReturnUrl = returnUrl },
                cancellationToken);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidOperationException(ex.Message);
        }

        var tokenization = new PaymentMethodTokenization
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            UserId = userId,
            Provider = provider,
            ProviderReference = result.ProviderReference,
            Status = result.Status == PaymentStatus.Failed
                ? PaymentTransactionStatus.Failed
                : PaymentTransactionStatus.Initiated,
            RawResponse = result.RawResponse,
            FailureReason = result.Error
        };

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            unitOfWork.PaymentMethodTokenization.Create(tokenization);
            return Task.CompletedTask;
        }, cancellationToken);

        return new TokenizationInitiationResponse
        {
            TokenizationId = tokenization.Id,
            ProviderReference = result.ProviderReference,
            RedirectUrl = result.RedirectUrl,
            Status = result.Status,
            Error = result.Error,
            ProviderStatusCode = result.ProviderStatusCode,
            ProviderErrorCode = result.ProviderErrorCode
        };
    }

    private ITokenizingPaymentGateway ResolveTokenizing(PaymentProvider provider)
    {
        var gateway = gatewayFactory.Resolve(provider);
        return gateway as ITokenizingPaymentGateway
            ?? throw new InvalidOperationException($"{provider} does not support saving payment methods.");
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
        {
            await ApplyResultAsync(payment, result, cancellationToken);
            return result;
        }

        // No matching Payment (real order) - this notification may be for a standalone
        // "save a card, no charge" request instead.
        var tokenization = await unitOfWork.PaymentMethodTokenization
            .FindByCondition(t => t.Provider == provider && t.ProviderReference == result.ProviderReference, trackChanges: true)
            .FirstOrDefaultAsync(cancellationToken);

        if (tokenization is not null)
            await ApplyTokenizationResultAsync(tokenization, result, cancellationToken);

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
        var order = await unitOfWork.Order
            .FindByCondition(o => o.Id == payment.OrderId, trackChanges: true)
            .Include(o => o.OrderItems)
                .ThenInclude(item => item.Product)
            .FirstOrDefaultAsync(cancellationToken);

        var paymentStatusChanged = payment.PaymentStatus != result.Status;
        var shouldDispatch = result.Status == PaymentStatus.Paid &&
                             order is not null &&
                             order.DeliveryId is null &&
                             deliveryDispatchService.RequiresDispatch(order);

        // Gateway callbacks and customer retries can deliver the same state more than once.
        // A paid physical order without a delivery is the exception: retry its interrupted dispatch
        // without adding another payment transaction to the ledger.
        if (!paymentStatusChanged && !shouldDispatch)
            return;

        var transaction = paymentStatusChanged ? new PaymentTransaction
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
        } : null;

        await unitOfWork.ExecuteInTransactionAsync(async _ =>
        {
            if (paymentStatusChanged)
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
                unitOfWork.PaymentTransaction.Create(transaction!);
            }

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

                // Records what card was used for display ("Visa •••• 1234") and, when the gateway
                // reported one (SavePaymentMethod:true request, or Tabadul creating a binding on
                // its own), the token/binding that lets a later payment charge it directly.
                if (paymentStatusChanged && result.Status == PaymentStatus.Paid)
                {
                    await userPaymentMethodService.UpsertFromPaymentAsync(
                        order.UserId,
                        payment.Provider,
                        result.CardLastFour,
                        result.CardBrand,
                        result.Token,
                        result.TokenType,
                        result.TokenExpiresAt,
                        payment.ProviderReference,
                        cancellationToken);
                }

                if (shouldDispatch)
                {
                    var delivery = await deliveryDispatchService.DispatchAsync(order, cancellationToken);
                    order.DeliveryId = delivery.Id;
                    order.Delivery = delivery;
                    order.Status = delivery.Status == DeliveryStatus.Pending
                        ? OrderStatus.Processing
                        : OrderStatus.Sent;
                    unitOfWork.Order.Update(order);
                }
            }
        }, cancellationToken);
    }

    private async Task ApplyTokenizationResultAsync(
        PaymentMethodTokenization tokenization,
        PaymentVerificationResult result,
        CancellationToken cancellationToken)
    {
        var newStatus = MapStatus(result.Status);
        if (tokenization.Status == newStatus)
            return;

        await unitOfWork.ExecuteInTransactionAsync(async _ =>
        {
            tokenization.Status = newStatus;
            tokenization.RawResponse = result.RawResponse;
            tokenization.FailureReason = result.Error;
            tokenization.UpdatedAt = DateTime.UtcNow;
            unitOfWork.PaymentMethodTokenization.Update(tokenization);

            if (result.Status == PaymentStatus.Paid && !string.IsNullOrWhiteSpace(result.Token))
            {
                await userPaymentMethodService.UpsertFromPaymentAsync(
                    tokenization.UserId,
                    tokenization.Provider,
                    result.CardLastFour,
                    result.CardBrand,
                    result.Token,
                    result.TokenType,
                    result.TokenExpiresAt,
                    tokenization.ProviderReference,
                    cancellationToken);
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
