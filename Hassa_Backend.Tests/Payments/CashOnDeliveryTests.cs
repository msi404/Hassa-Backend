using Hassa_Backend.Controllers;
using Hassa_Backend.Models.Boxy;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Deliveries;
using Hassa_Backend.Services.Fulfillment;
using Hassa_Backend.Services.Payments;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Net;
using System.Text.Json;
using Xunit;

namespace Hassa_Backend.Tests.Payments;

public sealed partial class UserPaymentMethodServiceTests
{
    private static Order CashOrder(ProductType type = ProductType.Device)
    {
        var order = new Order
        {
            Id = Guid.NewGuid(), UserId = Guid.NewGuid(), Currency = "IQD",
            OrderNumber = Order.GenerateNumber(), Status = OrderStatus.Pending,
            DeliveryAddressId = Guid.NewGuid(), RecipientName = "Customer", PhoneNumber = "07701234567",
            PreferredDeliveryTime = (DeliveryTimeSlot)0
        };
        var product = new Product
        {
            Id = Guid.NewGuid(), Title = "Device", Source = ProductSource.Nojoom,
            ProductType = type, Currency = "IQD", Price = 10_000,
            BrandId = Guid.NewGuid(), PlatformId = Guid.NewGuid()
        };
        order.AddOrIncrementItem(product, 3).Product = product;
        order.SetDeliveryFee(3_000);
        return order;
    }

    [Fact]
    public async Task Cash_confirmation_settles_to_processing_without_dispatching_to_boxy()
    {
        // A cash device order must sit in Processing, undispatched, until a call-center agent
        // manually confirms it from the dashboard (OrderService.ApplyFieldUpdateAsync) - the
        // customer's own checkout-confirm call must never trigger a Boxy dispatch by itself.
        await using var fixture = CreateFixture();
        var order = CashOrder();
        ConfigureCurrentUser(order.UserId);
        fixture.Context.Orders.Add(order);
        await fixture.Context.SaveChangesAsync();
        var dispatch = new CountingCashDispatch(delivery => fixture.Context.Deliveries.Add(delivery));
        var gateway = new PaymentGatewayService(fixture.UnitOfWork, new PaymentGatewayFactory([]),
            fixture.Service, dispatch, NullLogger<PaymentGatewayService>.Instance);
        var payment = await gateway.InitiatePaymentAsync(order.Id, PaymentProvider.CashOnDelivery);
        Assert.Equal(PaymentStatus.Pending, payment.Status);
        Assert.True(string.IsNullOrEmpty(payment.RedirectUrl));
        Assert.Equal(PaymentType.Cash, (await fixture.Context.Payments.SingleAsync()).PaymentType);
        Assert.Equal(PaymentStatus.Pending, (await gateway.VerifyPaymentAsync(payment.PaymentId)).Status);
        Assert.Equal(0, await gateway.ReconcilePendingPaymentsAsync(TimeSpan.Zero, TimeSpan.FromDays(1)));

        var fulfillment = new FulfillmentService(fixture.UnitOfWork, gateway, new UnusedLikeCardService(),
            new UnusedCardsService(), new NoCartReservationService(), dispatch,
            new EphemeralDataProtectionProvider(), NullLogger<FulfillmentService>.Instance);
        var first = await fulfillment.ConfirmAndFulfillAsync(payment.PaymentId);
        var second = await fulfillment.ConfirmAndFulfillAsync(payment.PaymentId);
        Assert.True(first.Fulfilled);
        Assert.True(second.Fulfilled);
        Assert.Equal(PaymentStatus.Pending, second.PaymentStatus);
        Assert.Equal(0, dispatch.Calls);
        Assert.Equal(OrderStatus.Processing, order.Status);
        Assert.Null(order.DeliveryId);
        Assert.Empty(await fixture.Context.Set<CardIssuance>().ToListAsync());

        ConfigureCurrentUser(Guid.NewGuid());
        await Assert.ThrowsAsync<InvalidOperationException>(() => fulfillment.ConfirmAndFulfillAsync(payment.PaymentId));
    }

    [Theory]
    [InlineData(ProductType.Card)]
    [InlineData(ProductType.CardPremium)]
    [InlineData(ProductType.Subscription)]
    public async Task Cash_rejects_digital_products_before_creating_a_payment(ProductType type)
    {
        await using var fixture = CreateFixture();
        var order = CashOrder(type);
        ConfigureCurrentUser(order.UserId);
        fixture.Context.Orders.Add(order);
        await fixture.Context.SaveChangesAsync();
        var gateway = new PaymentGatewayService(fixture.UnitOfWork, new PaymentGatewayFactory([]),
            fixture.Service, new CountingCashDispatch(), NullLogger<PaymentGatewayService>.Instance);
        await Assert.ThrowsAsync<InvalidOperationException>(() => gateway.InitiatePaymentAsync(order.Id, PaymentProvider.CashOnDelivery));
        Assert.Empty(await fixture.Context.Payments.ToListAsync());
    }

    [Fact]
    public void Cash_prices_match_total_with_discounts_shipping_and_rounding()
    {
        var order = CashOrder();
        order.ApplyPromotion(Guid.NewGuid(), 1_001);
        var products = BoxyDeliveryDispatchService.BuildCashProducts(order);
        Assert.Equal(order.TotalAmount, products.Sum(p => (decimal)p.Price * p.Quantity));
        Assert.Equal(3, products.Sum(p => p.Quantity));
        Assert.All(products, p => Assert.True(p.Price >= 0));
        Assert.Throws<InvalidOperationException>(() => CashOnDeliveryPolicy.Validate(order, true));
        Assert.Throws<InvalidOperationException>(() => CashOnDeliveryPolicy.Validate(order, false, true));
        order.OrderItems.First().Product.IsSubscription = true;
        Assert.Throws<InvalidOperationException>(() => CashOnDeliveryPolicy.Validate(order));
    }

    [Fact]
    public async Task Cash_collection_requires_delivery_and_exact_amount_and_records_one_audit()
    {
        await using var fixture = CreateFixture();
        var order = CashOrder();
        var delivery = new Delivery { Id = Guid.NewGuid(), Provider = "Boxy", Status = DeliveryStatus.Dispatched };
        order.Delivery = delivery;
        order.DeliveryId = delivery.Id;
        fixture.Context.Orders.Add(order);
        ConfigureCurrentUser(order.UserId);
        await fixture.Context.SaveChangesAsync();
        var gateway = new PaymentGatewayService(fixture.UnitOfWork, new PaymentGatewayFactory([]),
            fixture.Service, new CountingCashDispatch(), NullLogger<PaymentGatewayService>.Instance);
        var payment = await gateway.InitiatePaymentAsync(order.Id, PaymentProvider.CashOnDelivery);
        var staffId = Guid.NewGuid();
        ConfigureCurrentUser(staffId);
        var service = new CashCollectionService(fixture.UnitOfWork);
        var request = new CashCollectionRequest { Amount = order.TotalAmount, ReceiptReference = "boxy-receipt-001" };
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RecordAsync(payment.PaymentId, request, default));
        delivery.Status = DeliveryStatus.Delivered;
        order.Status = OrderStatus.Delivered;
        await fixture.Context.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RecordAsync(payment.PaymentId,
            new CashCollectionRequest { Amount = 1, ReceiptReference = "wrong" }, default));
        await service.RecordAsync(payment.PaymentId, request, default);
        await service.RecordAsync(payment.PaymentId, request, default);
        Assert.Equal(PaymentStatus.Paid, order.PaymentStatus);
        var audit = await fixture.Context.Set<PaymentTransaction>().SingleAsync(t => t.Status == PaymentTransactionStatus.Succeeded);
        Assert.Contains(staffId.ToString(), audit.RequestPayload);
        Assert.Contains(request.ReceiptReference, audit.RequestPayload);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, 0)]
    [InlineData(HttpStatusCode.NotFound, 1)]
    [InlineData(HttpStatusCode.ServiceUnavailable, 0)]
    public async Task Cash_boxy_checks_existing_shipment_before_posting(HttpStatusCode lookupStatus, int expectedPosts)
    {
        var handler = new CashBoxyHandler(lookupStatus);
        var client = new BoxyClient(new HttpClient(handler) { BaseAddress = new Uri("https://boxy.example/api/v1/") },
            Options.Create(new BoxyOptions { ApiKey = "test-key", ApiSecret = "test-secret" }),
            NullLogger<BoxyClient>.Instance);
        var request = new BoxyCreateOrderRequest { PaymentType = "COLLECT_ON_DELIVERY", CustomId = "order-1" };
        if (lookupStatus == HttpStatusCode.ServiceUnavailable)
            await Assert.ThrowsAsync<BoxyApiException>(() => client.CreateOrderAsync(request));
        else
            Assert.Equal("boxy-uid", (await client.CreateOrderAsync(request)).Uid);
        Assert.Equal(expectedPosts, handler.Posts);
    }

    private sealed class CountingCashDispatch(Action<Delivery>? create = null) : IDeliveryDispatchService
    {
        public int Calls { get; private set; }
        public bool RequiresDispatch(Order order) => true;
        public decimal GetDeliveryFee(Order order) => 3_000;
        public Task<Delivery> DispatchAsync(Order order, CancellationToken cancellationToken = default)
        {
            Calls++;
            var delivery = new Delivery { Id = Guid.NewGuid(), Provider = "Boxy", Status = DeliveryStatus.Dispatched };
            create?.Invoke(delivery);
            return Task.FromResult(delivery);
        }
    }

    private sealed class CashBoxyHandler(HttpStatusCode lookupStatus) : HttpMessageHandler
    {
        public int Posts { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Post)
            {
                Posts++;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"status":"success","object":{"order":{"uid":"boxy-uid"}}}""")
                });
            }
            Assert.Contains("custom-id/order-1", request.RequestUri!.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage(lookupStatus)
            {
                Content = new StringContent("""{"status":"success","object":{"uid":"boxy-uid"}}""")
            });
        }
    }
}
