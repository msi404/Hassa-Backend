using System.Text.Json;
using Hassa_Backend.Exceptions;
using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.UserManagment;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Services.BeinConnect;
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

    /// Re-fetches provider status for a payment-method setup and completes the same
    /// UserPaymentMethods row. This is the frontend recovery path when a webhook is delayed/missed.
    Task<UserPaymentMethodStatusDTO> VerifyPaymentMethodAsync(
        Guid userId,
        Guid paymentMethodId,
        CancellationToken cancellationToken = default);

    Task<PaymentVerificationResult> VerifyPaymentAsync(Guid paymentId, CancellationToken cancellationToken = default);
    Task<PaymentVerificationResult> HandleCallbackAsync(PaymentProvider provider, PaymentCallbackData data, CancellationToken cancellationToken = default);

    /// Verifies a gateway's signed redirect callback and returns the local Payment.Id it names.
    /// Throws InvalidOperationException when the callback is invalid or matches no known payment.
    Task<Guid> ResolveCallbackPaymentIdAsync(PaymentProvider provider, PaymentCallbackData data, CancellationToken cancellationToken = default);

    /// Re-checks provider status for payments stuck in Pending, for gateways (like QiCard) whose
    /// webhook may be missed or delayed. Only considers payments in the [minAge, maxAge) age window.
    Task<int> ReconcilePendingPaymentsAsync(TimeSpan minAge, TimeSpan maxAge, CancellationToken cancellationToken = default);
    Task<int> ReconcilePendingPaymentMethodsAsync(TimeSpan minAge, TimeSpan maxAge, CancellationToken cancellationToken = default);
}

public sealed class PaymentGatewayService(
    IUnitOfWork unitOfWork,
    IPaymentGatewayFactory gatewayFactory,
    IUserPaymentMethodService userPaymentMethodService,
    IDeliveryDispatchService deliveryDispatchService,
    ILogger<PaymentGatewayService> logger) : IPaymentGatewayService
{
    public Task<PaymentInitiationResponse> InitiatePaymentAsync(
        Guid orderId,
        PaymentProvider provider,
        bool appChannel = false,
        Guid? paymentMethodId = null,
        bool savePaymentMethod = false,
        CancellationToken cancellationToken = default)
        => provider == PaymentProvider.CashOnDelivery
            ? unitOfWork.ExecuteWithTransactionLockAsync(orderId,
                ct => InitiatePaymentCoreAsync(orderId, provider, appChannel, paymentMethodId, savePaymentMethod, ct),
                cancellationToken)
            : InitiatePaymentCoreAsync(orderId, provider, appChannel, paymentMethodId, savePaymentMethod, cancellationToken);

    private async Task<PaymentInitiationResponse> InitiatePaymentCoreAsync(
        Guid orderId, PaymentProvider provider, bool appChannel, Guid? paymentMethodId,
        bool savePaymentMethod, CancellationToken cancellationToken)
    {
        if (paymentMethodId.HasValue && savePaymentMethod)
            throw new BadRequestException("Choose an existing payment method or save a new one, not both.");

        var currentUserId = CurrentUser.GetUserId()
            ?? throw new UnauthorizedAccessException("Unable to resolve the current user.");

        // Ownership is part of the lookup so another user's order reads as missing (M-30).
        var order = await unitOfWork.Order
            .FindByCondition(o => o.Id == orderId && o.UserId == currentUserId, trackChanges: true)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new BadRequestException($"Order '{orderId}' was not found.");

        if (order.Status != OrderStatus.Pending || order.PaymentId.HasValue)
            throw new BadRequestException("The order is not in a valid state for payment initiation.");

        var orderReference = string.IsNullOrWhiteSpace(order.OrderNumber) ? order.Id.ToString() : order.OrderNumber;
        var localPaymentId = Guid.NewGuid();

        InitiatePaymentResult result;
        PaymentProvider effectiveProvider;
        object loggedRequest;

        if (provider == PaymentProvider.CashOnDelivery)
        {
            var items = await unitOfWork.OrderItem
                .FindByCondition(item => item.OrderId == order.Id, trackChanges: true)
                .Include(item => item.Product)
                .ToListAsync(cancellationToken);
            order.OrderItems = items;
            CashOnDeliveryPolicy.Validate(order, paymentMethodId.HasValue, savePaymentMethod);
            effectiveProvider = provider;
            result = new InitiatePaymentResult
            {
                ProviderReference = localPaymentId.ToString(),
                Status = PaymentStatus.Pending
            };
            loggedRequest = new { order.Id, order.TotalAmount, PaymentType = "CashOnDelivery" };
        }
        else if (paymentMethodId.HasValue)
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

            if (savePaymentMethod && gateway is not ITokenizingPaymentGateway)
                throw new BadRequestException($"{provider} does not support saving payment methods.");

            var request = new InitiatePaymentRequest
            {
                PaymentAttemptId = localPaymentId,
                OrderId = order.Id,
                OrderReference = orderReference,
                Amount = order.TotalAmount,
                Currency = "IQD",
                AppChannel = appChannel,
                UserId = order.UserId,
                SavePaymentMethod = savePaymentMethod
            };

            result = await gateway.InitiateAsync(request, cancellationToken);
            loggedRequest = request;
        }

        var payment = new Payment
        {
            Id = localPaymentId,
            CreatedAt = DateTime.UtcNow,
            OrderId = order.Id,
            Provider = effectiveProvider,
            PaymentType = effectiveProvider == PaymentProvider.CashOnDelivery ? PaymentType.Cash : PaymentType.CreditCard,
            Gateway = effectiveProvider.ToString(),
            Amount = order.TotalAmount,
            Currency = "IQD",
            ProviderReference = result.ProviderReference,
            PaymentId = result.ProviderReference,
            RedirectUrl = result.RedirectUrl,
            PaymentStatus = result.Status,
            // Raw gateway bodies can contain reusable card tokens or signed callback material.
            // ProviderReference/status/error retain the operationally useful fields.
            GatewayResponse = string.Empty,
            ErrorMessage = result.Error ?? string.Empty,
            SavePaymentMethodRequested = savePaymentMethod
        };

        var transaction = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            OrderId = order.Id,
            Provider = effectiveProvider.ToString(),
            TransactionId = string.IsNullOrWhiteSpace(result.ProviderReference) ? payment.Id.ToString() : result.ProviderReference,
            ProviderReference = result.ProviderReference,
            Status = result.Status switch
            {
                PaymentStatus.Paid => PaymentTransactionStatus.Succeeded,
                PaymentStatus.Failed => PaymentTransactionStatus.Failed,
                PaymentStatus.Refunded => PaymentTransactionStatus.Refunded,
                _ => PaymentTransactionStatus.Initiated
            },
            Amount = order.TotalAmount,
            Currency = "IQD",
            RequestPayload = JsonSerializer.Serialize(loggedRequest),
            ResponsePayload = null,
            FailureReason = result.Error
        };

        UserPaymentMethod? pendingPaymentMethod = null;
        if (savePaymentMethod
            && !paymentMethodId.HasValue
            && result.Status != PaymentStatus.Failed
            && !string.IsNullOrWhiteSpace(result.ProviderReference))
        {
            pendingPaymentMethod = new UserPaymentMethod
            {
                Id = Guid.NewGuid(),
                CreatedAt = DateTime.UtcNow,
                UserId = order.UserId,
                PaymentType = PaymentType.CreditCard,
                Provider = effectiveProvider,
                ProviderReference = result.ProviderReference,
                Status = UserPaymentMethodStatus.Pending,
                IsDefault = false
            };
        }

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            unitOfWork.Payment.Create(payment);
            unitOfWork.PaymentTransaction.Create(transaction);
            if (pendingPaymentMethod is not null)
                unitOfWork.UserPaymentMethod.Create(pendingPaymentMethod);
            // A rejected registration is retained as a payment-attempt audit record, but it must
            // not become the current payment of the reusable draft cart.
            order.PaymentId = result.Status == PaymentStatus.Failed ? null : payment.Id;
            order.Payment = result.Status == PaymentStatus.Failed ? null : payment;
            order.PaymentStatus = result.Status == PaymentStatus.Failed
                ? PaymentStatus.Pending
                : result.Status;
            if (result.Status == PaymentStatus.Failed)
                FailedPaymentCartRecovery.Restore(order);
            order.UpdatedAt = DateTime.UtcNow;
            unitOfWork.Order.Update(order);
            return Task.CompletedTask;
        }, cancellationToken);

        // A saved-token charge can complete synchronously. Run the normal paid-order transition
        // immediately instead of waiting for a callback that may contain no new state.
        if (result.Status == PaymentStatus.Paid)
        {
            await ApplyResultAsync(payment, new PaymentVerificationResult
            {
                Status = PaymentStatus.Paid,
                ProviderReference = result.ProviderReference,
                RawResponse = result.RawResponse
            }, cancellationToken);
        }

        return new PaymentInitiationResponse
        {
            PaymentId = payment.Id,
            TokenizationId = pendingPaymentMethod?.Id,
            Provider = effectiveProvider,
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
            throw new BadRequestException(ex.Message);
        }
        catch (HttpRequestException ex)
        {
            result = new InitiatePaymentResult
            {
                Status = PaymentStatus.Failed,
                Error = "The payment provider could not be reached.",
                ProviderStatusCode = ex.StatusCode.HasValue ? (int)ex.StatusCode.Value : null
            };
            logger.LogWarning(ex, "Payment-method setup initiation failed for {Provider}.", provider);
        }

        var paymentMethod = new UserPaymentMethod
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            UserId = userId,
            PaymentType = PaymentType.CreditCard,
            Provider = provider,
            ProviderReference = result.ProviderReference,
            Status = result.Status == PaymentStatus.Failed
                ? UserPaymentMethodStatus.Failed
                : UserPaymentMethodStatus.Pending,
            FailureReason = result.Error,
            IsDefault = false
        };

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            unitOfWork.UserPaymentMethod.Create(paymentMethod);
            return Task.CompletedTask;
        }, cancellationToken);

        return new TokenizationInitiationResponse
        {
            // Kept as TokenizationId for API compatibility; it is now the UserPaymentMethods ID.
            TokenizationId = paymentMethod.Id,
            ProviderReference = result.ProviderReference,
            RedirectUrl = result.RedirectUrl,
            Status = paymentMethod.Status,
            Error = result.Error,
            ProviderStatusCode = result.ProviderStatusCode,
            ProviderErrorCode = result.ProviderErrorCode
        };
    }

    public async Task<UserPaymentMethodStatusDTO> VerifyPaymentMethodAsync(
        Guid userId,
        Guid paymentMethodId,
        CancellationToken cancellationToken = default)
    {
        EnsureCurrentUserOwns(userId);

        var method = await unitOfWork.UserPaymentMethod
            .FindByCondition(m => m.Id == paymentMethodId && m.UserId == userId, trackChanges: true)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new BadRequestException("Payment method setup was not found.");

        if (string.IsNullOrWhiteSpace(method.ProviderReference))
            throw new BadRequestException("Payment method setup has no provider reference to verify.");

        var result = await gatewayFactory.Resolve(method.Provider)
            .VerifyAsync(method.ProviderReference, cancellationToken);

        await ApplyPaymentMethodResultAsync(method, result, cancellationToken);
        return await userPaymentMethodService.GetStatusAsync(userId, paymentMethodId, cancellationToken);
    }

    private ITokenizingPaymentGateway ResolveTokenizing(PaymentProvider provider)
    {
        var gateway = gatewayFactory.Resolve(provider);
        return gateway as ITokenizingPaymentGateway
            ?? throw new BadRequestException($"{provider} does not support saving payment methods.");
    }

    public async Task<PaymentVerificationResult> VerifyPaymentAsync(Guid paymentId, CancellationToken cancellationToken = default)
    {
        var currentUserId = CurrentUser.GetUserId()
            ?? throw new UnauthorizedAccessException("Unable to resolve the current user.");

        // Ownership is part of the lookup, so another user's payment is indistinguishable from a
        // missing one (M-30) - a separate ownership check used to answer 403 instead of 400.
        var payment = await unitOfWork.Payment
            .FindByCondition(p => p.Id == paymentId && p.Order.UserId == currentUserId, trackChanges: true)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new BadRequestException($"Payment '{paymentId}' was not found.");

        if (payment.Provider == PaymentProvider.CashOnDelivery)
            return new PaymentVerificationResult
            {
                Status = payment.PaymentStatus,
                ProviderReference = payment.ProviderReference
            };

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

        if (result.PaymentAttemptId is { } paymentAttemptId)
            return await HandlePaymentAttemptCallbackAsync(gateway, paymentAttemptId, result, cancellationToken);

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

        // No matching order payment: this may be a pending UserPaymentMethods setup.
        var paymentMethod = await unitOfWork.UserPaymentMethod
            .FindByCondition(m => m.Provider == provider && m.ProviderReference == result.ProviderReference, trackChanges: true)
            .FirstOrDefaultAsync(cancellationToken);

        if (paymentMethod is not null)
        {
            await ApplyPaymentMethodResultAsync(paymentMethod, result, cancellationToken);
            return result;
        }

        // The caller-supplied provider reference doesn't match any payment or payment-method we
        // know about. These callback endpoints are anonymous, so returning the gateway's raw
        // verification (status/token/card info) here would let anyone probe arbitrary provider
        // order ids for their payment status and card-binding token (see H-42).
        return new PaymentVerificationResult
        {
            Status = PaymentStatus.Failed,
            ProviderReference = result.ProviderReference,
            Error = "Payment not found."
        };
    }

    // The callback was signed by the provider and names our own Payment.Id. Load that payment,
    // make sure the provider transaction matches it, then confirm the state by inquiry exactly
    // like VerifyPaymentAsync does.
    private async Task<PaymentVerificationResult> HandlePaymentAttemptCallbackAsync(
        IPaymentGateway gateway,
        Guid paymentAttemptId,
        PaymentVerificationResult callback,
        CancellationToken cancellationToken)
    {
        var payment = await FindCallbackPaymentAsync(gateway.Provider, paymentAttemptId, callback, cancellationToken);
        if (payment is null)
        {
            return new PaymentVerificationResult
            {
                Status = PaymentStatus.Failed,
                ProviderReference = callback.ProviderReference,
                Error = "Payment not found."
            };
        }

        var result = await gateway.VerifyAsync(payment.ProviderReference, cancellationToken);
        await ApplyResultAsync(payment, result, cancellationToken);
        return result;
    }

    public async Task<Guid> ResolveCallbackPaymentIdAsync(
        PaymentProvider provider,
        PaymentCallbackData data,
        CancellationToken cancellationToken = default)
    {
        var gateway = gatewayFactory.Resolve(provider);
        var callback = await gateway.HandleCallbackAsync(data, cancellationToken);

        if (callback.PaymentAttemptId is not { } paymentAttemptId)
            throw new BadRequestException(callback.Error ?? "Invalid payment callback.");

        var payment = await FindCallbackPaymentAsync(provider, paymentAttemptId, callback, cancellationToken)
            ?? throw new BadRequestException("Payment was not found.");

        return payment.Id;
    }

    // The signed callback names our Payment.Id; it must also agree with the provider transaction
    // we stored at initiation, or the callback belongs to some other payment.
    private async Task<Payment?> FindCallbackPaymentAsync(
        PaymentProvider provider,
        Guid paymentAttemptId,
        PaymentVerificationResult callback,
        CancellationToken cancellationToken)
    {
        var payment = await unitOfWork.Payment
            .FindByCondition(p => p.Id == paymentAttemptId && p.Provider == provider, trackChanges: true)
            .FirstOrDefaultAsync(cancellationToken);

        if (payment is null || string.IsNullOrWhiteSpace(payment.ProviderReference) ||
            (!string.IsNullOrWhiteSpace(callback.ProviderReference) &&
             callback.ProviderReference != payment.ProviderReference))
        {
            logger.LogWarning(
                "{Provider} callback for payment {PaymentId} did not match a known payment.",
                provider,
                paymentAttemptId);
            return null;
        }

        return payment;
    }

    public async Task<int> ReconcilePendingPaymentsAsync(TimeSpan minAge, TimeSpan maxAge, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var newestEligible = now - minAge;
        var oldestEligible = now - maxAge;

        var pending = await unitOfWork.Payment
            .FindByCondition(p =>
                p.PaymentStatus == PaymentStatus.Pending
                && p.Provider != PaymentProvider.CashOnDelivery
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

    public async Task<int> ReconcilePendingPaymentMethodsAsync(
        TimeSpan minAge,
        TimeSpan maxAge,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var newestEligible = now - minAge;
        var oldestEligible = now - maxAge;

        var pending = await unitOfWork.UserPaymentMethod
            .FindByCondition(m =>
                m.Status == UserPaymentMethodStatus.Pending &&
                m.ProviderReference != null &&
                m.ProviderReference != "" &&
                m.CreatedAt <= newestEligible &&
                m.CreatedAt >= oldestEligible,
                trackChanges: true)
            .ToListAsync(cancellationToken);

        var updated = 0;
        foreach (var method in pending)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var result = await gatewayFactory.Resolve(method.Provider)
                    .VerifyAsync(method.ProviderReference!, cancellationToken);

                if (result.Status == PaymentStatus.Pending)
                    continue;

                await ApplyPaymentMethodResultAsync(method, result, cancellationToken);
                updated++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex,
                    "Payment-method reconciliation failed for method {PaymentMethodId} ({Provider}).",
                    method.Id,
                    method.Provider);
            }
        }

        return updated;
    }

    private Task ApplyResultAsync(Payment payment, PaymentVerificationResult result, CancellationToken cancellationToken)
        => unitOfWork.ExecuteWithTransactionLockAsync(payment.OrderId, async ct =>
        {
            await ApplyResultCoreAsync(payment, result, ct);
            return true;
        }, cancellationToken);

    private async Task ApplyResultCoreAsync(Payment payment, PaymentVerificationResult result, CancellationToken cancellationToken)
    {
        // The provider request ran before the order lock was acquired; another callback may
        // have committed in the meantime. Read scalar state without the tracked entity cache.
        payment.PaymentStatus = await unitOfWork.Payment
            .FindByCondition(p => p.Id == payment.Id, trackChanges: false)
            .Select(p => p.PaymentStatus)
            .SingleAsync(cancellationToken);
        // A delayed failure must never reopen an order whose payment already succeeded.
        if (payment.PaymentStatus == PaymentStatus.Paid &&
            result.Status is PaymentStatus.Pending or PaymentStatus.Failed)
        {
            result.Status = PaymentStatus.Paid;
            result.Error = null;
            result.ErrorCode = null;
            return;
        }

        var currentOrder = await unitOfWork.Order
            .FindByCondition(o => o.Id == payment.OrderId, trackChanges: false)
            .Select(o => new { o.PaymentId, o.Status, o.PaymentStatus })
            .FirstOrDefaultAsync(cancellationToken);

        var order = await unitOfWork.Order
            .FindByCondition(o => o.Id == payment.OrderId, trackChanges: true)
            .Include(o => o.OrderItems)
                .ThenInclude(item => item.Product)
            .Include(o => o.OrderItems)
                .ThenInclude(item => item.BeinConnectSubscription)
            .FirstOrDefaultAsync(cancellationToken);

        // Failed attempts remain in the ledger after the cart is made retryable. Their later
        // callbacks must not change or fulfill the cart, or replace a newer payment attempt.
        if (currentOrder?.PaymentId != payment.Id)
            order = null;
        else if (order is not null)
        {
            order.Status = currentOrder.Status;
            order.PaymentStatus = currentOrder.PaymentStatus;
        }

        var paymentStatusChanged = payment.PaymentStatus != result.Status;
        UserPaymentMethod? pendingPaymentMethod = null;
        if (payment.SavePaymentMethodRequested
            && order is not null
            && !string.IsNullOrWhiteSpace(payment.ProviderReference))
        {
            pendingPaymentMethod = await unitOfWork.UserPaymentMethod
                .FindByCondition(m =>
                    m.UserId == order.UserId
                    && m.Provider == payment.Provider
                    && m.ProviderReference == payment.ProviderReference
                    && (m.Status == UserPaymentMethodStatus.Pending
                        || m.Status == UserPaymentMethodStatus.Failed),
                    trackChanges: true)
                .FirstOrDefaultAsync(cancellationToken);
        }

        var shouldDispatch = result.Status == PaymentStatus.Paid &&
                             order is not null &&
                             order.DeliveryId is null &&
                              deliveryDispatchService.RequiresDispatch(order);
        var shouldCapturePaymentMethod = result.Status == PaymentStatus.Paid &&
                                         payment.SavePaymentMethodRequested &&
                                         !string.IsNullOrWhiteSpace(result.Token) &&
                                         order is not null;
        var shouldUpdatePendingPaymentMethod = pendingPaymentMethod is not null
                                               && result.Status != PaymentStatus.Pending;
        var shouldFinalizePaidOrder = result.Status == PaymentStatus.Paid &&
                                      order is not null &&
                                      order.Status is OrderStatus.Draft or OrderStatus.Pending;
        var shouldRestoreCart = result.Status == PaymentStatus.Failed &&
                                order is not null && FailedPaymentCartRecovery.CanRestore(order);

        var shouldCreateBeinSubscriptions = result.Status == PaymentStatus.Paid &&
            order is not null && order.OrderItems.Any(item =>
                item.BeinConnectSubscription is null && BeinConnectSubscriptionFactory.IsEligible(item));
        var shouldQueuePaidWebhook = result.Status == PaymentStatus.Paid && order is not null &&
            !await PaymentPaidWebhookOutbox.ExistsAsync(unitOfWork, payment.Id, cancellationToken);

        // Gateway callbacks and customer retries can deliver the same state more than once.
        // A paid physical order without a delivery is the exception: retry its interrupted dispatch
        // without adding another payment transaction to the ledger.
        if (!paymentStatusChanged
            && !shouldDispatch
            && !shouldCapturePaymentMethod
            && !shouldUpdatePendingPaymentMethod
            && !shouldFinalizePaidOrder
            && !shouldRestoreCart
            && !shouldCreateBeinSubscriptions
            && !shouldQueuePaidWebhook)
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
            ResponsePayload = null,
            FailureReason = result.Error
        } : null;

        await unitOfWork.ExecuteInTransactionAsync(async _ =>
        {
            if (paymentStatusChanged)
            {
                payment.PaymentStatus = result.Status;
                payment.GatewayResponse = string.Empty;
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
                    PaymentStatus.Paid when paymentStatusChanged || order.Status is OrderStatus.Draft or OrderStatus.Pending => OrderStatus.Confirmed,
                    PaymentStatus.Failed => OrderStatus.Rejected,
                    PaymentStatus.Refunded => OrderStatus.Refunded,
                    _ => order.Status
                };
                if (shouldRestoreCart)
                    FailedPaymentCartRecovery.Restore(order);
                order.UpdatedAt = DateTime.UtcNow;
                unitOfWork.Order.Update(order);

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

                // All payment-success paths create pending records, even for digital products
                // without a courier dispatch. Repeated callbacks also repair missing records.
                if (result.Status == PaymentStatus.Paid)
                {
                    foreach (var subscription in BeinConnectSubscriptionFactory.BuildMissingForPaidOrder(order))
                        unitOfWork.BeinConnectSubscription.Create(subscription);
                }

                if (shouldQueuePaidWebhook)
                    PaymentPaidWebhookOutbox.Enqueue(unitOfWork, payment, order);

                if (shouldCapturePaymentMethod)
                {
                    await userPaymentMethodService.UpsertVerifiedTokenAsync(
                        order.UserId,
                        payment.Provider,
                        result.CardLastFour,
                        result.CardBrand,
                        result.Token!,
                        result.TokenType,
                        result.TokenExpiresAt,
                        result.ProviderReference,
                        pendingPaymentMethod?.Id,
                        cancellationToken);
                }
                else if (shouldUpdatePendingPaymentMethod)
                {
                    pendingPaymentMethod!.Status = result.Status switch
                    {
                        PaymentStatus.Failed => UserPaymentMethodStatus.Failed,
                        PaymentStatus.Refunded => UserPaymentMethodStatus.Failed,
                        _ => UserPaymentMethodStatus.Pending
                    };
                    pendingPaymentMethod.FailureReason = result.Status == PaymentStatus.Paid
                        ? "The payment succeeded, but the provider has not returned a reusable token yet."
                        : result.Error;
                    pendingPaymentMethod.UpdatedAt = DateTime.UtcNow;
                    unitOfWork.UserPaymentMethod.Update(pendingPaymentMethod);
                }
            }
        }, cancellationToken);
    }

    private async Task ApplyPaymentMethodResultAsync(
        UserPaymentMethod paymentMethod,
        PaymentVerificationResult result,
        CancellationToken cancellationToken)
    {
        await unitOfWork.ExecuteInTransactionAsync(async _ =>
        {
            if (result.Status == PaymentStatus.Paid && !string.IsNullOrWhiteSpace(result.Token))
            {
                await userPaymentMethodService.UpsertVerifiedTokenAsync(
                    paymentMethod.UserId,
                    paymentMethod.Provider,
                    result.CardLastFour,
                    result.CardBrand,
                    result.Token!,
                    result.TokenType,
                    result.TokenExpiresAt,
                    paymentMethod.ProviderReference,
                    paymentMethod.Id,
                    cancellationToken);
                return;
            }

            // A provider can report SUCCESS before the reusable token becomes visible. Keep the
            // row pending so a later callback/manual verify/reconciliation can finish it.
            paymentMethod.Status = result.Status switch
            {
                PaymentStatus.Failed => UserPaymentMethodStatus.Failed,
                PaymentStatus.Refunded => UserPaymentMethodStatus.Failed,
                _ => UserPaymentMethodStatus.Pending
            };
            paymentMethod.FailureReason = result.Status == PaymentStatus.Paid
                ? "The provider completed setup but has not returned a reusable token yet."
                : result.Error;
            paymentMethod.UpdatedAt = DateTime.UtcNow;

            if (paymentMethod.Status == UserPaymentMethodStatus.Failed && paymentMethod.IsDefault)
            {
                paymentMethod.IsDefault = false;
                unitOfWork.UserPaymentMethod.Update(paymentMethod);
                await unitOfWork.SaveChangesAsync(cancellationToken);

                var replacement = await unitOfWork.UserPaymentMethod
                    .FindByCondition(m =>
                        m.UserId == paymentMethod.UserId &&
                        m.Id != paymentMethod.Id &&
                        m.Status == UserPaymentMethodStatus.Active &&
                        m.Token != "" &&
                        (!m.TokenExpiresAt.HasValue || m.TokenExpiresAt > DateTime.UtcNow),
                        trackChanges: true)
                    .OrderByDescending(m => m.CreatedAt)
                    .FirstOrDefaultAsync(cancellationToken);

                if (replacement is not null)
                {
                    replacement.IsDefault = true;
                    replacement.UpdatedAt = DateTime.UtcNow;
                    unitOfWork.UserPaymentMethod.Update(replacement);
                }
            }

            unitOfWork.UserPaymentMethod.Update(paymentMethod);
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
