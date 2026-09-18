using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Services;
using Hassa_Backend.Services.Payments;
using Hassa_Backend.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Hassa_Backend.Tests.Payments;

public sealed partial class UserPaymentMethodServiceTests
{
    [Theory]
    [InlineData("verify")]
    [InlineData("callback")]
    [InlineData("reconcile")]
    public async Task Failed_payment_preserves_cart_items_and_allows_a_new_attempt(string failurePath)
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        ConfigureCurrentUser(userId);
        var product = new Product
        {
            Id = Guid.NewGuid(), Title = "Retry card", Currency = "IQD", Price = 1000,
            IsPublished = true, CartLimit = 5, BrandId = Guid.NewGuid(), PlatformId = Guid.NewGuid()
        };
        fixture.Context.Products.Add(product);
        await fixture.Context.SaveChangesAsync();
        var cartService = new CartService(fixture.UnitOfWork, new NoCartReservationService());
        var initialCart = await cartService.AddItemAsync(new AddCartItemDTO { ProductId = product.Id, Quantity = 2 });
        var initialItem = Assert.Single(initialCart.OrderItems);
        var order = await fixture.Context.Orders.SingleAsync();
        order.Status = OrderStatus.Pending; // Checkout freezes the cart before calling the gateway.
        await fixture.Context.SaveChangesAsync();
        var gateway = new RetryCartGateway();
        var service = new PaymentGatewayService(fixture.UnitOfWork, new PaymentGatewayFactory([gateway]),
            fixture.Service, new NoDeliveryDispatchService(), NullLogger<PaymentGatewayService>.Instance);
        var first = await service.InitiatePaymentAsync(order.Id, PaymentProvider.QiCard);

        // The submitted items remain visible, and edits cannot create a second cart while charging.
        var pendingCart = await cartService.GetCartAsync();
        Assert.NotNull(pendingCart);
        Assert.Equal(OrderStatus.Pending, pendingCart.Status);
        Assert.Equal(initialItem.Id, Assert.Single(pendingCart.OrderItems).Id);
        await Assert.ThrowsAsync<CartException>(() => cartService.AddItemAsync(
            new AddCartItemDTO { ProductId = product.Id, Quantity = 1 }));
        await Assert.ThrowsAsync<CartException>(() => cartService.UpdateItemAsync(initialItem.Id!.Value, 3));
        await Assert.ThrowsAsync<CartException>(() => cartService.ClearAsync());

        gateway.ResultStatus = PaymentStatus.Failed;
        if (failurePath == "callback")
            await service.HandleCallbackAsync(PaymentProvider.QiCard, new PaymentCallbackData { RawBody = first.ProviderReference });
        else if (failurePath == "reconcile")
            Assert.Equal(1, await service.ReconcilePendingPaymentsAsync(TimeSpan.Zero, TimeSpan.FromHours(1)));
        else
            await service.VerifyPaymentAsync(first.PaymentId);

        var restored = await cartService.GetCartAsync();
        Assert.NotNull(restored);
        Assert.Equal(initialCart.Id, restored.Id);
        Assert.Equal(OrderStatus.Draft, restored.Status);
        Assert.Null(restored.PaymentId);
        Assert.Equal(initialItem.Id, Assert.Single(restored.OrderItems).Id);
        Assert.Equal(2, Assert.Single(restored.OrderItems).Quantity);
        Assert.Equal(PaymentStatus.Failed, (await fixture.Context.Payments.SingleAsync()).PaymentStatus);

        await cartService.UpdateItemAsync(initialItem.Id!.Value, 3);
        order.Status = OrderStatus.Pending;
        await fixture.Context.SaveChangesAsync();
        var retry = await service.InitiatePaymentAsync(order.Id, PaymentProvider.QiCard);
        Assert.NotEqual(first.PaymentId, retry.PaymentId);
        Assert.Equal(3000, (await fixture.Context.Payments.SingleAsync(p => p.Id == retry.PaymentId)).Amount);

        // Repeated failure, delayed pending, and even a late success for the old attempt may
        // update its ledger entry, but must never change or fulfill the edited cart/new attempt.
        foreach (var lateStatus in new[] { PaymentStatus.Failed, PaymentStatus.Pending, PaymentStatus.Paid })
        {
            gateway.ResultStatus = lateStatus;
            await service.HandleCallbackAsync(PaymentProvider.QiCard,
                new PaymentCallbackData { RawBody = first.ProviderReference });
            Assert.Equal(retry.PaymentId, order.PaymentId);
            Assert.Equal(OrderStatus.Pending, order.Status);
            Assert.Equal(PaymentStatus.Pending, order.PaymentStatus);
        }
        Assert.Empty(await fixture.Context.Set<PaymentPaidWebhookEvent>().ToListAsync());

        gateway.ResultStatus = PaymentStatus.Paid;
        await service.VerifyPaymentAsync(retry.PaymentId);
        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.Null(await cartService.GetCartAsync());
        Assert.Equal(3, Assert.Single(order.OrderItems).Quantity);

        gateway.ResultStatus = PaymentStatus.Failed;
        await service.HandleCallbackAsync(PaymentProvider.QiCard, new PaymentCallbackData { RawBody = retry.ProviderReference });
        Assert.Equal(OrderStatus.Confirmed, order.Status);
        Assert.Equal(PaymentStatus.Paid, order.PaymentStatus);
        Assert.Null(await cartService.GetCartAsync());
    }

    private sealed class RetryCartGateway : IPaymentGateway
    {
        public PaymentProvider Provider => PaymentProvider.QiCard;
        public PaymentStatus ResultStatus { get; set; } = PaymentStatus.Pending;

        public Task<InitiatePaymentResult> InitiateAsync(InitiatePaymentRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(new InitiatePaymentResult
            {
                ProviderReference = Guid.NewGuid().ToString(), Status = PaymentStatus.Pending,
                RedirectUrl = "https://provider/form"
            });

        public Task<PaymentVerificationResult> VerifyAsync(string providerReference, CancellationToken cancellationToken = default)
            => Task.FromResult(new PaymentVerificationResult
            {
                ProviderReference = providerReference, Status = ResultStatus,
                Error = ResultStatus == PaymentStatus.Failed ? "Payment declined." : null
            });

        public Task<PaymentVerificationResult> HandleCallbackAsync(PaymentCallbackData data, CancellationToken cancellationToken = default)
            => VerifyAsync(data.RawBody, cancellationToken);
    }
}
