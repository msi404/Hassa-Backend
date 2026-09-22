using System.Text.Json;
using Hassa_Backend.Controllers;
using Hassa_Backend.Exceptions;
using Hassa_Backend.Models.BeinConnect;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Models.Sms;
using Hassa_Backend.Models.Whatsapp;
using Hassa_Backend.Services;
using Hassa_Backend.Services.Auth;
using Hassa_Backend.Services.BeinConnect;
using Hassa_Backend.Services.Fulfillment;
using Hassa_Backend.Services.Payments;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Hassa_Backend.Tests.Payments;

public sealed partial class UserPaymentMethodServiceTests
{
    [Fact]
    public async Task Bein_cash_waits_for_collection_before_offering_or_allowing_activation()
    {
        await using var fixture = CreateFixture();
        var item = await SeedBeinItem(fixture, pendingRecord: false, type: ProductType.DevicePremium);
        item.Product.IsSubscription = false; // A physical premium device with bundled BeIN.
        var order = item.Order;
        order.Status = OrderStatus.Pending;
        order.PaymentStatus = PaymentStatus.Pending;
        order.DeliveryAddressId = Guid.NewGuid();
        await fixture.Context.SaveChangesAsync();
        ConfigureCurrentUser(order.UserId);
        var dispatch = new CountingCashDispatch(delivery => fixture.Context.Deliveries.Add(delivery));
        var gateway = new PaymentGatewayService(fixture.UnitOfWork, new PaymentGatewayFactory([]),
            fixture.Service, dispatch, NullLogger<PaymentGatewayService>.Instance);
        var payment = await gateway.InitiatePaymentAsync(order.Id, PaymentProvider.CashOnDelivery);
        var fulfillment = new FulfillmentService(fixture.UnitOfWork, gateway, new UnusedLikeCardService(),
            new UnusedCardsService(), new NoCartReservationService(), dispatch,
            new EphemeralDataProtectionProvider(), NullLogger<FulfillmentService>.Instance);
        using var otp = new BeinOtpHarness();
        var provider = new SuccessfulBeinConnectClient();
        var activation = CreateBeinService(fixture, provider, otp.Service);

        var pending = await fulfillment.ConfirmAndFulfillAsync(payment.PaymentId);
        Assert.Equal(PaymentStatus.Pending, pending.PaymentStatus);
        Assert.Equal(OrderStatus.Processing, order.Status);
        Assert.Null(order.DeliveryId);
        Assert.False(Assert.Single(pending.Cards).RequiresBeinActivation);
        Assert.Empty(await fixture.Context.BeinConnectSubscriptions.ToListAsync());
        Assert.Empty(await fixture.Context.PaymentPaidWebhookEvents.ToListAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            activation.UpdateSubscriptionAsync(item.Id, BeinForm("07801234567")));

        // Simulate a call-center agent manually confirming from the dashboard - the only thing
        // that actually dispatches to Boxy (OrderService.ApplyFieldUpdateAsync) - followed by the
        // courier delivering. Delivery alone does not prove that cash has been collected.
        var delivery = new Delivery { Id = Guid.NewGuid(), Provider = "Boxy", Status = DeliveryStatus.Delivered };
        fixture.Context.Deliveries.Add(delivery);
        order.Delivery = delivery;
        order.DeliveryId = delivery.Id;
        order.Status = OrderStatus.Delivered;
        await fixture.Context.SaveChangesAsync();
        Assert.False(Assert.Single(await fulfillment.GetCardsForOrderAsync(order.Id)).RequiresBeinActivation);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            activation.UpdateSubscriptionAsync(item.Id, BeinForm()));
        Assert.Equal(0, provider.Calls);
        Assert.Equal(0, otp.Sends);

        ConfigureCurrentUser(Guid.NewGuid());
        var collection = new CashCollectionService(fixture.UnitOfWork);
        var receipt = new CashCollectionRequest { Amount = order.TotalAmount, ReceiptReference = "bein-cash-receipt" };
        await collection.RecordAsync(payment.PaymentId, receipt, default);
        await collection.RecordAsync(payment.PaymentId, receipt, default);
        Assert.Equal(PaymentStatus.Paid, order.PaymentStatus);
        Assert.False((await fixture.Context.BeinConnectSubscriptions.SingleAsync()).IsClaimed);
        var paidEvent = await fixture.Context.PaymentPaidWebhookEvents.SingleAsync();
        using var cashPayload = JsonDocument.Parse(paidEvent.Payload);
        Assert.Equal("CashOnDelivery", cashPayload.RootElement.GetProperty("provider").GetString());
        Assert.Equal(item.Id, cashPayload.RootElement.GetProperty("unclaimedBeinOrderItemIds")[0].GetGuid());
        Assert.Equal(0, provider.Calls);

        ConfigureCurrentUser(order.UserId);
        Assert.True(Assert.Single(await fulfillment.GetCardsForOrderAsync(order.Id)).RequiresBeinActivation);
        var activated = await activation.UpdateSubscriptionAsync(item.Id, BeinForm());
        Assert.True(activated.IsClaimed);
        Assert.Equal(1, provider.Calls);
        Assert.False(Assert.Single(await fulfillment.GetCardsForOrderAsync(order.Id)).RequiresBeinActivation);
    }

    [Theory]
    [InlineData("07701234567")]
    [InlineData("+964 770 123 4567")]
    [InlineData("009647701234567")]
    [InlineData("7701234567")]
    public async Task Bein_account_phone_activates_without_otp_or_card_issuance(string phone)
    {
        await using var fixture = CreateFixture();
        var item = await SeedBeinItem(fixture);
        ConfigureCurrentUser(item.Order.UserId);
        using var otp = new BeinOtpHarness();
        var provider = new SuccessfulBeinConnectClient();
        var service = CreateBeinService(fixture, provider, otp.Service);

        var result = await service.UpdateSubscriptionAsync(item.Id, BeinForm(phone));
        var retry = await service.UpdateSubscriptionAsync(item.Id, BeinForm("07801234567"));

        Assert.True(result.IsClaimed);
        Assert.False(result.RequiresOtp);
        Assert.Equal(result.Id, retry.Id);
        Assert.Equal("9647701234567", retry.PhoneNumber);
        Assert.Equal(1, provider.Calls);
        Assert.Equal(0, otp.Sends);
        Assert.Equal("internal-plan", provider.PlanId);
        Assert.Empty(await fixture.Context.Set<CardIssuance>().ToListAsync());
    }

    [Theory]
    [InlineData(OtpDeliveryChannel.SMS)]
    [InlineData(OtpDeliveryChannel.WHATSAPP)]
    public async Task Bein_different_phone_requires_otp_then_claims_existing_record(OtpDeliveryChannel channel)
    {
        await using var fixture = CreateFixture();
        var item = await SeedBeinItem(fixture);
        ConfigureCurrentUser(item.Order.UserId);
        using var otp = new BeinOtpHarness();
        var provider = new SuccessfulBeinConnectClient();
        var service = CreateBeinService(fixture, provider, otp.Service);
        var controller = new BeinController(service);
        var request = BeinForm("0780 123 4567");
        request.OtpChannel = channel;

        var challenge = Assert.IsType<ObjectResult>(await controller.UpdateSubscription(item.Id, request, default));
        Assert.Equal(202, challenge.StatusCode);
        var pending = Assert.IsType<BaseResponse<BeinSubscriptionUpdateResult>>(challenge.Value).Data!;
        Assert.True(pending.RequiresOtp);
        Assert.False(pending.IsClaimed);
        Assert.Equal("", pending.PhoneNumber);
        Assert.Equal(0, provider.Calls);
        Assert.Equal("9647801234567", otp.Phone);
        Assert.Equal(channel, otp.Channel);

        request.OtpCode = otp.Code;
        var activated = Assert.IsType<ObjectResult>(await controller.UpdateSubscription(item.Id, request, default));
        Assert.Equal(200, activated.StatusCode);
        var result = Assert.IsType<BaseResponse<BeinSubscriptionUpdateResult>>(activated.Value).Data!;
        Assert.Equal(pending.Id, result.Id);
        Assert.True(result.IsClaimed);
        Assert.False(result.RequiresOtp);
        Assert.Equal("9647801234567", result.PhoneNumber);
        Assert.Equal("+9647801234567", provider.Phone);
        Assert.Equal(1, provider.Calls);
        Assert.Single(await fixture.Context.BeinConnectSubscriptions.ToListAsync());
        Assert.False((await otp.Service.VerifyOtpAsync(request.Phone, request.OtpCode!)).IsSuccess);
        Assert.Equal("9647701234567", item.Order.User.PhoneNumber);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Bein_wrong_code_or_code_for_another_phone_cannot_activate(bool anotherPhone)
    {
        await using var fixture = CreateFixture();
        var item = await SeedBeinItem(fixture);
        ConfigureCurrentUser(item.Order.UserId);
        using var otp = new BeinOtpHarness();
        var provider = new SuccessfulBeinConnectClient();
        var service = CreateBeinService(fixture, provider, otp.Service);
        var request = BeinForm("07801234567");
        await service.UpdateSubscriptionAsync(item.Id, request);
        request.OtpCode = anotherPhone ? otp.Code : otp.Code == "000000" ? "111111" : "000000";
        if (anotherPhone)
            request.Phone = "07901234567";

        var error = await Assert.ThrowsAsync<BeinOtpException>(() => service.UpdateSubscriptionAsync(item.Id, request));
        Assert.Equal(400, error.StatusCode);
        Assert.Equal(0, provider.Calls);
        Assert.False((await fixture.Context.BeinConnectSubscriptions.SingleAsync()).IsClaimed);
    }

    [Fact]
    public async Task Bein_otp_delivery_failure_returns_503_without_activation()
    {
        await using var fixture = CreateFixture();
        var item = await SeedBeinItem(fixture);
        ConfigureCurrentUser(item.Order.UserId);
        using var otp = new BeinOtpHarness { FailDelivery = true };
        var provider = new SuccessfulBeinConnectClient();
        var controller = new BeinController(CreateBeinService(fixture, provider, otp.Service));

        var response = Assert.IsType<ObjectResult>(await controller.UpdateSubscription(
            item.Id, BeinForm("07801234567"), default));

        Assert.Equal(503, response.StatusCode);
        Assert.Equal(0, provider.Calls);
        Assert.False((await fixture.Context.BeinConnectSubscriptions.SingleAsync()).IsClaimed);
    }

    [Theory]
    [InlineData(PaymentStatus.Pending)]
    [InlineData(PaymentStatus.Failed)]
    [InlineData(PaymentStatus.Refunded)]
    public async Task Bein_unpaid_or_refunded_order_never_sends_otp_or_activates(PaymentStatus status)
    {
        await using var fixture = CreateFixture();
        var item = await SeedBeinItem(fixture);
        item.Order.PaymentStatus = status;
        await fixture.Context.SaveChangesAsync();
        ConfigureCurrentUser(item.Order.UserId);
        using var otp = new BeinOtpHarness();
        var provider = new SuccessfulBeinConnectClient();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateBeinService(fixture, provider, otp.Service).UpdateSubscriptionAsync(item.Id, BeinForm("07801234567")));
        Assert.Equal(0, otp.Sends);
        Assert.Equal(0, provider.Calls);
    }

    [Fact]
    public async Task Bein_requires_owned_preexisting_record()
    {
        await using var fixture = CreateFixture();
        var item = await SeedBeinItem(fixture, pendingRecord: false);
        using var otp = new BeinOtpHarness();
        var provider = new SuccessfulBeinConnectClient();
        var service = CreateBeinService(fixture, provider, otp.Service);
        ConfigureCurrentUser(Guid.NewGuid());
        await Assert.ThrowsAsync<ResourceNotFoundException>(() => service.UpdateSubscriptionAsync(item.Id, BeinForm()));
        ConfigureCurrentUser(item.Order.UserId);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateSubscriptionAsync(item.Id, BeinForm()));
        Assert.Empty(await fixture.Context.BeinConnectSubscriptions.ToListAsync());
        Assert.Equal(0, provider.Calls);
        Assert.Equal(0, otp.Sends);
    }

    [Theory]
    [InlineData(ProductType.CardPremium, "verify")]
    [InlineData(ProductType.CardPremium, "callback")]
    [InlineData(ProductType.CardPremium, "reconcile")]
    [InlineData(ProductType.DevicePremium, "verify")]
    public async Task Bein_gateway_payment_creates_pending_record_without_fulfillment(ProductType type, string path)
    {
        await using var fixture = CreateFixture();
        var item = await SeedBeinItem(fixture, pendingRecord: false, type: type);
        item.Order.PaymentStatus = PaymentStatus.Pending;
        item.Order.Status = OrderStatus.Pending;
        var payment = new Payment
        {
            Id = Guid.NewGuid(), OrderId = item.OrderId, Provider = PaymentProvider.QiCard,
            ProviderReference = "bein-payment", PaymentId = "bein-payment", PaymentStatus = PaymentStatus.Pending,
            Amount = item.Order.TotalAmount, Currency = "IQD", CreatedAt = DateTime.UtcNow.AddMinutes(-10)
        };
        item.Order.PaymentId = payment.Id;
        fixture.Context.Payments.Add(payment);
        await fixture.Context.SaveChangesAsync();
        ConfigureCurrentUser(item.Order.UserId);
        var gateway = new PaymentGatewayService(fixture.UnitOfWork,
            new PaymentGatewayFactory([new BeinPaidGateway()]), fixture.Service,
            new NoDeliveryDispatchService(), NullLogger<PaymentGatewayService>.Instance);

        if (path == "callback")
            await gateway.HandleCallbackAsync(PaymentProvider.QiCard, new PaymentCallbackData());
        else if (path == "reconcile")
            await gateway.ReconcilePendingPaymentsAsync(TimeSpan.Zero, TimeSpan.FromDays(1));
        else
            await gateway.VerifyPaymentAsync(payment.Id);
        await gateway.VerifyPaymentAsync(payment.Id);

        var record = await fixture.Context.BeinConnectSubscriptions.SingleAsync();
        Assert.Equal(item.Id, record.OrderItemId);
        Assert.Equal(item.Order.UserId, record.UserId);
        Assert.False(record.IsClaimed);
        Assert.Empty(await fixture.Context.Set<CardIssuance>().ToListAsync());
        var paidEvent = await fixture.Context.PaymentPaidWebhookEvents.SingleAsync();
        using var payload = JsonDocument.Parse(paidEvent.Payload);
        Assert.Equal(payment.Id, payload.RootElement.GetProperty("eventId").GetGuid());
        Assert.Equal("payment.paid", payload.RootElement.GetProperty("eventType").GetString());
        Assert.Equal(item.Id, payload.RootElement.GetProperty("unclaimedBeinOrderItemIds")[0].GetGuid());
        Assert.DoesNotContain("internal-plan", paidEvent.Payload);
    }

    [Fact]
    public async Task Bein_repeated_paid_callback_repairs_missing_record_without_resetting_delivery()
    {
        await using var fixture = CreateFixture();
        var item = await SeedBeinItem(fixture, pendingRecord: false);
        item.Order.Status = OrderStatus.Delivered;
        var payment = new Payment
        {
            Id = Guid.NewGuid(), OrderId = item.OrderId, Provider = PaymentProvider.QiCard,
            ProviderReference = "bein-payment", PaymentId = "bein-payment", PaymentStatus = PaymentStatus.Paid,
            Amount = item.Order.TotalAmount, Currency = "IQD"
        };
        item.Order.PaymentId = payment.Id;
        fixture.Context.Payments.Add(payment);
        await fixture.Context.SaveChangesAsync();
        var gateway = new PaymentGatewayService(fixture.UnitOfWork,
            new PaymentGatewayFactory([new BeinPaidGateway()]), fixture.Service,
            new NoDeliveryDispatchService(), NullLogger<PaymentGatewayService>.Instance);

        await gateway.HandleCallbackAsync(PaymentProvider.QiCard, new PaymentCallbackData());
        await gateway.HandleCallbackAsync(PaymentProvider.QiCard, new PaymentCallbackData());

        Assert.Single(await fixture.Context.BeinConnectSubscriptions.ToListAsync());
        Assert.Equal(OrderStatus.Delivered, item.Order.Status);
        Assert.Empty(await fixture.Context.PaymentTransactions.ToListAsync());
    }

    [Fact]
    public async Task Bein_history_removes_plan_identifiers_from_nested_provider_payloads()
    {
        await using var fixture = CreateFixture();
        var item = await SeedBeinItem(fixture, type: ProductType.DevicePremium);
        item.BeinSubscriptionJson = """{"id":"subscription","premium_plan_id":"secret","nested":[{"plan_id":"secret","premiumPlanId":"secret","status":"active"}]}""";
        await fixture.Context.SaveChangesAsync();
        ConfigureCurrentUser(item.Order.UserId);
        var fulfillment = new FulfillmentService(fixture.UnitOfWork, null!, new UnusedLikeCardService(),
            new UnusedCardsService(), new NoCartReservationService(), new NoDeliveryDispatchService(),
            new EphemeralDataProtectionProvider(), NullLogger<FulfillmentService>.Instance);

        var cards = await fulfillment.GetCardsForOrderAsync(item.OrderId);
        var json = JsonSerializer.Serialize(cards);
        Assert.DoesNotContain("secret", json);
        Assert.DoesNotContain("PlanId", json);
        Assert.Contains("subscription", json);
        Assert.Contains("active", json);
        Assert.Contains("secret", item.BeinSubscriptionJson);
    }

    [Theory]
    [InlineData(typeof(ProductDTO))]
    [InlineData(typeof(IssuedCardDTO))]
    [InlineData(typeof(IssuedCardSummaryDTO))]
    [InlineData(typeof(BeinSubscriptionUpdateResult))]
    public void Bein_response_contracts_do_not_expose_plan_ids(System.Type responseType)
        => Assert.DoesNotContain(responseType.GetProperties(), property => property.Name.Contains("PlanId"));

    private static BeinSubscriptionUpdateRequest BeinForm(string phone = "07701234567") => new()
    {
        FirstName = "Ahmed", LastName = "Ali", Phone = phone, ProvinceId = 1
    };

    private static BeinConnectService CreateBeinService(TestFixture fixture, IBeinConnectClient provider, IOTPServices otp,
        BeinPhoneVerificationService? phoneVerification = null)
        => new(provider, fixture.UnitOfWork, otp,
            phoneVerification ?? new BeinPhoneVerificationService(new EphemeralDataProtectionProvider(), TimeProvider.System),
            NullLogger<BeinConnectService>.Instance);

    private static async Task<OrderItem> SeedBeinItem(
        TestFixture fixture, bool pendingRecord = true, ProductType type = ProductType.CardPremium)
    {
        var user = new User { Id = Guid.NewGuid(), UserName = "bein-user", FullName = "Account Owner", PhoneNumber = "9647701234567" };
        var product = new Product
        {
            Id = Guid.NewGuid(), Title = "BeIN", ProductType = type, IsSubscription = true,
            PremiumPlanId = "internal-plan", Currency = "IQD", Price = 25_000,
            BrandId = Guid.NewGuid(), PlatformId = Guid.NewGuid(), Source = ProductSource.Nojoom
        };
        var order = new Order
        {
            Id = Guid.NewGuid(), UserId = user.Id, User = user, OrderNumber = Order.GenerateNumber(),
            Currency = "IQD", PaymentStatus = PaymentStatus.Paid, Status = OrderStatus.Confirmed
        };
        var item = order.AddOrIncrementItem(product, 1);
        item.Order = order;
        item.Product = product;
        if (pendingRecord)
            BeinConnectSubscriptionFactory.BuildMissingForPaidOrder(order);
        fixture.Context.Orders.Add(order);
        await fixture.Context.SaveChangesAsync();
        return item;
    }

    private sealed class BeinPaidGateway : IPaymentGateway
    {
        public PaymentProvider Provider => PaymentProvider.QiCard;
        public Task<InitiatePaymentResult> InitiateAsync(InitiatePaymentRequest request, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
        public Task<PaymentVerificationResult> VerifyAsync(string providerReference, CancellationToken cancellationToken = default)
            => Task.FromResult(new PaymentVerificationResult { Status = PaymentStatus.Paid, ProviderReference = providerReference });
        public Task<PaymentVerificationResult> HandleCallbackAsync(PaymentCallbackData data, CancellationToken cancellationToken = default)
            => VerifyAsync("bein-payment", cancellationToken);
    }

    private sealed class BeinOtpHarness : ISmsService, IWhatsAppService, IDisposable
    {
        private readonly MemoryCache cache = new(new MemoryCacheOptions());
        public OTPService Service { get; }
        public string? Code { get; private set; }
        public string? Phone { get; private set; }
        public OtpDeliveryChannel Channel { get; private set; }
        public int Sends { get; private set; }
        public bool FailDelivery { get; init; }
        public BeinOtpHarness() => Service = new OTPService(
            cache,
            this,
            this,
            new StubEnvironment { EnvironmentName = Environments.Development },
            NullLogger<OTPService>.Instance);
        public Task<SmsResponse> SendOtpAsync(string phoneNumber, string otp, string language = "en", CancellationToken cancellationToken = default)
        {
            Capture(phoneNumber, otp, OtpDeliveryChannel.SMS);
            return Task.FromResult(new SmsResponse());
        }
        public Task<WhatsAppResponse> SendAuthCodeAsync(string phoneNumber, string templateName, string language, string code, CancellationToken cancellationToken = default)
        {
            Capture(phoneNumber, code, OtpDeliveryChannel.WHATSAPP);
            return Task.FromResult(new WhatsAppResponse());
        }
        private void Capture(string phone, string code, OtpDeliveryChannel channel)
        {
            if (FailDelivery) throw new HttpRequestException("Delivery unavailable");
            Sends++;
            Phone = phone;
            Code = code;
            Channel = channel;
        }
        public void Dispose() => cache.Dispose();
    }

    private sealed class StubEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
