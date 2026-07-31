using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Interfaces;
using Hassa_Backend.Services.Payments;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public sealed class CheckoutService(
    IUnitOfWork unitOfWork,
    IPaymentGatewayService paymentGatewayService) : ICheckoutService
{
    public async Task<CheckoutResponse> CheckoutAsync(CheckoutRequest request, CancellationToken cancellationToken = default)
    {
        var userId = CurrentUser.GetUserId()
            ?? throw new InvalidOperationException("Unable to resolve the current user.");

        var order = await unitOfWork.Order
            .FindByCondition(o => o.UserId == userId && o.Status == OrderStatus.Draft, trackChanges: true)
            .Include(o => o.OrderItems)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("The cart is empty.");

        if (order.OrderItems.Count == 0)
            throw new InvalidOperationException("The cart is empty.");

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            if (string.IsNullOrWhiteSpace(order.OrderNumber))
                order.OrderNumber = Order.GenerateNumber();
            order.Comments = request.Comments ?? order.Comments;
            order.PromotionId = request.PromotionId ?? order.PromotionId;
            order.UpdatedAt = DateTime.UtcNow;
            order.RecalculateTotals();
            unitOfWork.Order.Update(order);
            return Task.CompletedTask;
        }, cancellationToken);

        var payment = await paymentGatewayService.InitiatePaymentAsync(order.Id, request.Provider, cancellationToken);

        // Keep the order as a draft when the gateway declines registration so the
        // customer can correct the issue and retry checkout without a new cart.
        if (payment.Status == PaymentStatus.Failed)
            throw new InvalidOperationException(payment.Error ?? "The payment provider could not initiate the payment.");

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            order.Status = OrderStatus.Pending;
            order.UpdatedAt = DateTime.UtcNow;
            unitOfWork.Order.Update(order);
            return Task.CompletedTask;
        }, cancellationToken);

        return new CheckoutResponse
        {
            Order = order.Adapt<OrderDTO>(),
            PaymentId = payment.PaymentId,
            RedirectUrl = payment.RedirectUrl,
            PaymentStatus = payment.Status
        };
    }
}
