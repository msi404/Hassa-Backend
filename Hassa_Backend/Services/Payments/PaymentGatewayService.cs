using System.Text.Json;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.Payments;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services.Payments;

public interface IPaymentGatewayService
{
    Task<PaymentInitiationResponse> InitiatePaymentAsync(Guid orderId, PaymentProvider provider, CancellationToken cancellationToken = default);
    Task<PaymentVerificationResult> VerifyPaymentAsync(Guid paymentId, CancellationToken cancellationToken = default);
    Task<PaymentVerificationResult> HandleCallbackAsync(PaymentProvider provider, PaymentCallbackData data, CancellationToken cancellationToken = default);
}

public sealed class PaymentGatewayService(
    IUnitOfWork unitOfWork,
    IPaymentGatewayFactory gatewayFactory) : IPaymentGatewayService
{
    public async Task<PaymentInitiationResponse> InitiatePaymentAsync(
        Guid orderId,
        PaymentProvider provider,
        CancellationToken cancellationToken = default)
    {
        var order = await unitOfWork.Order
            .FindByCondition(o => o.Id == orderId, trackChanges: true)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException($"Order '{orderId}' was not found.");

        var gateway = gatewayFactory.Resolve(provider);

        var request = new InitiatePaymentRequest
        {
            OrderId = order.Id,
            OrderReference = string.IsNullOrWhiteSpace(order.OrderNumber) ? order.Id.ToString() : order.OrderNumber,
            Amount = order.TotalAmount,
            Currency = "IQD"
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
            Error = result.Error
        };
    }

    public async Task<PaymentVerificationResult> VerifyPaymentAsync(Guid paymentId, CancellationToken cancellationToken = default)
    {
        var payment = await unitOfWork.Payment
            .FindByCondition(p => p.Id == paymentId, trackChanges: true)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException($"Payment '{paymentId}' was not found.");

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

    private async Task ApplyResultAsync(Payment payment, PaymentVerificationResult result, CancellationToken cancellationToken)
    {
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

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            payment.PaymentStatus = result.Status;
            payment.GatewayResponse = result.RawResponse;
            payment.ErrorMessage = result.Error ?? string.Empty;
            payment.UpdatedAt = DateTime.UtcNow;
            unitOfWork.Payment.Update(payment);
            unitOfWork.PaymentTransaction.Create(transaction);

            if (order is not null)
            {
                order.Status = result.Status switch
                {
                    PaymentStatus.Paid => OrderStatus.Confirmed,
                    PaymentStatus.Failed => OrderStatus.Rejected,
                    PaymentStatus.Refunded => OrderStatus.Refunded,
                    _ => order.Status
                };
                order.UpdatedAt = DateTime.UtcNow;
                unitOfWork.Order.Update(order);
            }

            return Task.CompletedTask;
        }, cancellationToken);
    }

    private static PaymentTransactionStatus MapStatus(PaymentStatus status) => status switch
    {
        PaymentStatus.Paid => PaymentTransactionStatus.Succeeded,
        PaymentStatus.Failed => PaymentTransactionStatus.Failed,
        PaymentStatus.Refunded => PaymentTransactionStatus.Refunded,
        _ => PaymentTransactionStatus.Pending
    };
}
