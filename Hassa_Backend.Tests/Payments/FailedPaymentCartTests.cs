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
using Microsoft.Extensions.Options;
using Hassa_Backend.Models.Payments.QiCard;
using Hassa_Backend.Models.Payments.Tabadul;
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
        var cartService = new CartService(fixture.UnitOfWork, new NoCartReservationService(), new NoDeliveryDispatchService());
        var initialCart = await cartService.AddItemAsync(new AddCartItemDTO { ProductId = product.Id, Quantity = 2 });
        var initialItem = Assert.Single(initialCart.OrderItems);
        var order = await fixture.Context.Orders.SingleAsync();
        order.Status = OrderStatus.Pending; // Checkout freezes the cart before calling the gateway.
        await fixture.Context.SaveChangesAsync();
        var gateway = new RetryCartGateway();
        var service = new PaymentGatewayService(fixture.UnitOfWork, new PaymentGatewayFactory([gateway]),
            fixture.Service, new NoDeliveryDispatchService(), NullLogger<PaymentGatewayService>.Instance);
        var first = await service.InitiatePaymentAsync(order.Id, PaymentProvider.QiCard);

        // While the checkout is unresolved, the order is never surfaced as "the cart" at all —
        // the user isn't stuck behind it and can shop again immediately.
        Assert.Null(await cartService.GetCartAsync());
        await Assert.ThrowsAsync<CartException>(() => cartService.UpdateItemAsync(initialItem.Id!.Value, 3));
        await Assert.ThrowsAsync<CartException>(() => cartService.RemoveItemAsync(initialItem.Id!.Value));
        Assert.Null(await cartService.ClearAsync());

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

    [Theory]
    [InlineData("get")]
    [InlineData("update")]
    [InlineData("remove")]
    [InlineData("clear")]
    public async Task Cart_operations_treat_an_unresolved_pending_order_as_no_cart(string action)
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        ConfigureCurrentUser(userId);
        var product = new Product
        {
            Id = Guid.NewGuid(), Title = "Editable card", Currency = "IQD", Price = 1000,
            IsPublished = true, CartLimit = 5, BrandId = Guid.NewGuid(), PlatformId = Guid.NewGuid()
        };
        fixture.Context.Products.Add(product);
        await fixture.Context.SaveChangesAsync();
        var cart = new CartService(fixture.UnitOfWork, new NoCartReservationService(), new NoDeliveryDispatchService());
        var initial = await cart.AddItemAsync(new AddCartItemDTO { ProductId = product.Id, Quantity = 2 });
        var itemId = Assert.Single(initial.OrderItems).Id!.Value;
        var order = await fixture.Context.Orders.SingleAsync();
        order.Status = OrderStatus.Pending;
        await fixture.Context.SaveChangesAsync();
        fixture.Context.ChangeTracker.Clear();

        // No Draft exists for this user, so the Pending order (still awaiting its gateway result)
        // must never be treated as "the cart" — regardless of which operation is called.
        switch (action)
        {
            case "update":
                await Assert.ThrowsAsync<CartException>(() => cart.UpdateItemAsync(itemId, 3));
                break;
            case "remove":
                await Assert.ThrowsAsync<CartException>(() => cart.RemoveItemAsync(itemId));
                break;
            case "clear":
                Assert.Null(await cart.ClearAsync());
                break;
            default:
                Assert.Null(await cart.GetCartAsync());
                break;
        }

        var stored = await fixture.Context.Orders.SingleAsync();
        Assert.Equal(OrderStatus.Pending, stored.Status);
        Assert.Single(await fixture.Context.OrderItems.ToListAsync());
    }

    [Theory]
    [InlineData(OrderStatus.Pending)]
    [InlineData(OrderStatus.Rejected)]
    public async Task Repeated_recorded_failure_repairs_the_order_even_without_a_payment_status_change(OrderStatus status)
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        ConfigureCurrentUser(userId);
        var order = new Order { Id = Guid.NewGuid(), UserId = userId, Status = status, PaymentStatus = PaymentStatus.Failed };
        var payment = new Payment
        {
            Id = Guid.NewGuid(), OrderId = order.Id, Provider = PaymentProvider.QiCard,
            ProviderReference = Guid.NewGuid().ToString(), PaymentStatus = PaymentStatus.Failed
        };
        order.PaymentId = payment.Id;
        fixture.Context.Orders.Add(order);
        fixture.Context.Payments.Add(payment);
        await fixture.Context.SaveChangesAsync();
        fixture.Context.ChangeTracker.Clear();
        var gateway = new RetryCartGateway { ResultStatus = PaymentStatus.Failed };
        var service = new PaymentGatewayService(fixture.UnitOfWork, new PaymentGatewayFactory([gateway]),
            fixture.Service, new NoDeliveryDispatchService(), NullLogger<PaymentGatewayService>.Instance);

        await service.VerifyPaymentAsync(payment.Id);

        var restored = await fixture.Context.Orders.SingleAsync();
        Assert.Equal(OrderStatus.Draft, restored.Status);
        Assert.Null(restored.PaymentId);
        Assert.Equal(PaymentStatus.Pending, restored.PaymentStatus);
        Assert.Empty(await fixture.Context.PaymentTransactions.ToListAsync());
    }

    [Fact]
    public async Task Unresolved_payment_still_prevents_cart_changes()
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        ConfigureCurrentUser(userId);
        var product = new Product { Id = Guid.NewGuid(), IsPublished = true, Currency = "IQD", Price = 1000 };
        fixture.Context.Products.Add(product);
        await fixture.Context.SaveChangesAsync();
        var gateway = new RetryCartGateway();
        var payments = new PaymentGatewayService(fixture.UnitOfWork, new PaymentGatewayFactory([gateway]),
            fixture.Service, new NoDeliveryDispatchService(), NullLogger<PaymentGatewayService>.Instance);
        var cart = new CartService(fixture.UnitOfWork, new NoCartReservationService(), new NoDeliveryDispatchService());
        var initial = await cart.AddItemAsync(new AddCartItemDTO { ProductId = product.Id, Quantity = 1 });
        var order = await fixture.Context.Orders.SingleAsync();
        order.Status = OrderStatus.Pending;
        await fixture.Context.SaveChangesAsync();
        var payment = await payments.InitiatePaymentAsync(order.Id, PaymentProvider.QiCard);

        await Assert.ThrowsAsync<CartException>(() => cart.RemoveItemAsync(Assert.Single(initial.OrderItems).Id!.Value));
        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(payment.PaymentId, order.PaymentId);
        Assert.Single(await fixture.Context.OrderItems.ToListAsync());
    }

    [Theory]
    [InlineData("qi", "not-json", 200)]
    [InlineData("qi", "null", 200)]
    [InlineData("tabadul", "not-json", 200)]
    [InlineData("tabadul", "{\"errorCode\":\"6\",\"errorMessage\":\"Unavailable\"}", 200)]
    [InlineData("tabadul", "unavailable", 503)]
    public async Task Unreadable_payment_status_is_not_a_decline_that_unlocks_the_cart(string provider, string body, int httpStatus)
    {
        var client = new HttpClient(new CapturingHandler(new HttpResponseMessage((System.Net.HttpStatusCode)httpStatus)
        {
            Content = new StringContent(body)
        }));
        IPaymentGateway gateway = provider == "qi"
            ? new QiCardGateway(client, Options.Create(new QiCardOptions { BaseUrl = "https://provider/" }), NullLogger<QiCardGateway>.Instance)
            : new TabadulGateway(client, Options.Create(new TabadulOptions { BaseUrl = "https://provider/" }), NullLogger<TabadulGateway>.Instance);

        var result = await gateway.VerifyAsync("payment-reference");

        Assert.Equal(PaymentStatus.Pending, result.Status);
        Assert.NotNull(result.Error);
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
