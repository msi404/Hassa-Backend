using System.Net;
using System.Text.Json;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Models.Payments.Tabadul;
using Hassa_Backend.Services.Payments;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Hassa_Backend.Tests.Payments;

public sealed partial class UserPaymentMethodServiceTests
{
    private const string TabadulRegistration = """{"orderId":"epg-order","formUrl":"https://epg.test/pay"}""";
    // EPG-compatible fixtures; the merchant collection does not contain status responses.
    private const string TabadulExtendedBinding = """
        {"errorCode":"0","orderStatus":2,
         "bindingInfo":{"bindingId":"saved-binding","clientId":"customer"},
         "cardAuthInfo":{"maskedPan":"411111**1234","paymentSystem":"VISA"}}
        """;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Tabadul_register_only_requests_card_saving_when_selected(bool saveCard)
    {
        using var handler = new TabadulSequenceHandler(_ => (HttpStatusCode.OK, TabadulRegistration));
        using var client = new HttpClient(handler);
        var gateway = CreateTabadulGateway(client);
        var userId = Guid.NewGuid();

        var result = await gateway.InitiateAsync(new InitiatePaymentRequest
        {
            OrderReference = "order-1", Amount = 12.5m, UserId = userId,
            SavePaymentMethod = saveCard, ReturnUrl = "https://store.test/return"
        });

        var request = Assert.Single(handler.Requests);
        Assert.Equal("/register.do", request.Path);
        Assert.Equal("12500", request.Form["amount"]);
        Assert.Equal("368", request.Form["currency"]);
        Assert.Equal("https://store.test/return", request.Form["returnUrl"]);
        Assert.Equal(saveCard, request.Form.ContainsKey("clientId"));
        if (saveCard)
            Assert.Equal(userId.ToString(), request.Form["clientId"]);
        Assert.False(request.Form.ContainsKey("bindingId"));
        Assert.Equal(PaymentStatus.Pending, result.Status);
        Assert.Equal("https://epg.test/pay", result.RedirectUrl);
    }

    [Theory]
    [InlineData("{\"OrderStatus\":2,\"BindingId\":\"saved-binding\",\"Pan\":\"411111**1234\"}")]
    [InlineData(TabadulExtendedBinding)]
    public async Task Tabadul_captures_binding_from_status_without_an_extra_lookup(string response)
    {
        using var handler = new TabadulSequenceHandler(_ => (HttpStatusCode.OK, response));
        using var client = new HttpClient(handler);

        var result = await CreateTabadulGateway(client).VerifyAsync("epg-order");

        Assert.Single(handler.Requests);
        Assert.Equal(PaymentStatus.Paid, result.Status);
        Assert.Equal("saved-binding", result.Token);
        Assert.Equal("binding", result.TokenType);
        Assert.Equal("1234", result.CardLastFour);
    }

    [Theory]
    [InlineData(0, PaymentStatus.Pending)]
    [InlineData(3, PaymentStatus.Failed)]
    [InlineData(4, PaymentStatus.Refunded)]
    [InlineData(6, PaymentStatus.Failed)]
    public async Task Tabadul_does_not_capture_a_binding_for_an_unpaid_order(int status, PaymentStatus expected)
    {
        using var handler = new TabadulSequenceHandler(_ => (HttpStatusCode.OK,
            JsonSerializer.Serialize(new { orderStatus = status, bindingId = "do-not-save" })));
        using var client = new HttpClient(handler);

        var result = await CreateTabadulGateway(client).VerifyAsync("epg-order");

        Assert.Equal(expected, result.Status);
        Assert.Null(result.Token);
        Assert.Null(result.TokenType);
        Assert.Single(handler.Requests);
    }

    [Theory]
    [InlineData(503, "unavailable")]
    [InlineData(200, "not-json")]
    [InlineData(200, "{\"errorCode\":5,\"bindingId\":\"invalid\"}")]
    [InlineData(200, "{\"orderStatus\":6,\"bindingId\":\"declined\"}")]
    [InlineData(200, "{\"orderStatus\":2}")]
    public async Task Tabadul_binding_lookup_failure_preserves_successful_payment(int httpStatus, string body)
    {
        using var handler = new TabadulSequenceHandler(path => path == "/getOrderStatus.do"
            ? (HttpStatusCode.OK, "{\"OrderStatus\":2}")
            : ((HttpStatusCode)httpStatus, body));
        using var client = new HttpClient(handler);

        var result = await CreateTabadulGateway(client).VerifyAsync("epg-order");

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal(PaymentStatus.Paid, result.Status);
        Assert.Null(result.Token);
    }

    [Fact]
    public async Task Tabadul_binding_lookup_honors_caller_cancellation()
    {
        using var cts = new CancellationTokenSource();
        using var handler = new TabadulSequenceHandler(path =>
        {
            if (path == "/getOrderStatusExtended.do")
            {
                cts.Cancel();
                cts.Token.ThrowIfCancellationRequested();
            }
            return (HttpStatusCode.OK, "{\"OrderStatus\":2}");
        });
        using var client = new HttpClient(handler);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateTabadulGateway(client).VerifyAsync("epg-order", cts.Token));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Tabadul_checkout_saves_only_with_consent_and_reuses_encrypted_binding(bool saveCard)
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        ConfigureCurrentUser(userId);
        var order = NewTabadulOrder(userId);
        fixture.Context.Orders.Add(order);
        await fixture.Context.SaveChangesAsync();
        using var handler = new TabadulSequenceHandler(path => (HttpStatusCode.OK, path switch
        {
            "/register.do" => TabadulRegistration,
            "/getOrderStatus.do" => "{\"OrderStatus\":2,\"ErrorCode\":0}",
            "/getOrderStatusExtended.do" => TabadulExtendedBinding,
            _ => throw new InvalidOperationException("Unexpected endpoint")
        }));
        using var client = new HttpClient(handler);
        var service = new PaymentGatewayService(fixture.UnitOfWork,
            new PaymentGatewayFactory([CreateTabadulGateway(client)]), fixture.Service,
            new NoDeliveryDispatchService(), NullLogger<PaymentGatewayService>.Instance);

        var initiated = await service.InitiatePaymentAsync(order.Id, PaymentProvider.Tabadul, savePaymentMethod: saveCard);
        Assert.Equal(saveCard, initiated.TokenizationId.HasValue);
        await service.VerifyPaymentAsync(initiated.PaymentId);
        await service.VerifyPaymentAsync(initiated.PaymentId);
        var methods = await fixture.Service.GetForUserAsync(userId);
        if (!saveCard)
        {
            Assert.Empty(methods);
            Assert.Empty(await fixture.Context.UserPaymentMethods.ToListAsync());
            return;
        }

        var method = Assert.Single(methods);
        Assert.Equal(initiated.TokenizationId, method.Id);
        Assert.Equal("1234", method.LastFour);
        Assert.Equal("VISA", method.CardBrand);
        Assert.Equal("binding", method.TokenType);
        var stored = await fixture.Context.UserPaymentMethods.SingleAsync();
        Assert.Equal(UserPaymentMethodStatus.Active, stored.Status);
        Assert.StartsWith("hassa-dp:v1:", stored.Token);
        Assert.DoesNotContain("saved-binding", JsonSerializer.Serialize(method));
        var loggedPayloads = await fixture.Context.PaymentTransactions
            .Select(transaction => new { transaction.RequestPayload, transaction.ResponsePayload })
            .ToListAsync();
        Assert.DoesNotContain("saved-binding", JsonSerializer.Serialize(loggedPayloads));

        var nextOrder = NewTabadulOrder(userId);
        fixture.Context.Orders.Add(nextOrder);
        await fixture.Context.SaveChangesAsync();
        var reused = await service.InitiatePaymentAsync(nextOrder.Id, PaymentProvider.QiCard, paymentMethodId: method.Id);
        Assert.Equal(PaymentProvider.Tabadul, reused.Provider);
        Assert.Equal(PaymentStatus.Pending, reused.Status);
        Assert.Equal("https://epg.test/pay", reused.RedirectUrl);
        Assert.Equal("saved-binding", handler.Requests.Last().Form["bindingId"]);
        Assert.Equal(userId.ToString(), handler.Requests.Last().Form["clientId"]);

        ConfigureCurrentUser(Guid.NewGuid());
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => fixture.Service.GetDecryptedTokenAsync(Guid.NewGuid(), method.Id));
    }

    [Fact]
    public async Task Tabadul_delayed_binding_activates_same_setup_through_verify_endpoint_flow()
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        ConfigureCurrentUser(userId);
        var order = NewTabadulOrder(userId);
        fixture.Context.Orders.Add(order);
        await fixture.Context.SaveChangesAsync();
        var bindingAvailable = false;
        using var handler = new TabadulSequenceHandler(path => (HttpStatusCode.OK, path switch
        {
            "/register.do" => TabadulRegistration,
            "/getOrderStatus.do" => "{\"OrderStatus\":2}",
            "/getOrderStatusExtended.do" => bindingAvailable ? TabadulExtendedBinding : "{\"orderStatus\":2}",
            _ => throw new InvalidOperationException("Unexpected endpoint")
        }));
        using var client = new HttpClient(handler);
        var service = new PaymentGatewayService(fixture.UnitOfWork,
            new PaymentGatewayFactory([CreateTabadulGateway(client)]), fixture.Service,
            new NoDeliveryDispatchService(), NullLogger<PaymentGatewayService>.Instance);
        var initiated = await service.InitiatePaymentAsync(order.Id, PaymentProvider.Tabadul, savePaymentMethod: true);

        var callback = await service.HandleCallbackAsync(PaymentProvider.Tabadul, new PaymentCallbackData
        {
            Query = new Dictionary<string, string> { ["mdOrder"] = "epg-order", ["bindingId"] = "untrusted-binding" }
        });
        Assert.Equal(PaymentStatus.Paid, callback.Status);
        var pending = await fixture.Service.GetStatusAsync(userId, initiated.TokenizationId!.Value);
        Assert.Equal(UserPaymentMethodStatus.Pending, pending.Status);
        Assert.Empty(await fixture.Service.GetForUserAsync(userId));

        bindingAvailable = true;
        var ready = await service.VerifyPaymentMethodAsync(userId, pending.Id);
        Assert.True(ready.IsReady);
        Assert.Equal(pending.Id, ready.Id);
        Assert.Equal("1234", ready.PaymentMethod!.LastFour);
        Assert.Equal("saved-binding", (await fixture.Service.GetDecryptedTokenAsync(userId, ready.Id)).Token);
        Assert.Single(await fixture.Context.UserPaymentMethods.ToListAsync());
        Assert.Equal(PaymentStatus.Paid, (await fixture.Context.Payments.SingleAsync()).PaymentStatus);
    }

    [Fact]
    public async Task Tabadul_rejects_saved_card_requests_without_customer_or_binding()
    {
        using var handler = new TabadulSequenceHandler(_ => throw new InvalidOperationException("No request expected"));
        using var client = new HttpClient(handler);
        var gateway = CreateTabadulGateway(client);
        await Assert.ThrowsAsync<InvalidOperationException>(() => gateway.InitiateAsync(new InitiatePaymentRequest { SavePaymentMethod = true }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => gateway.ChargeTokenAsync(new ChargeTokenRequest { Token = "binding" }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => gateway.ChargeTokenAsync(new ChargeTokenRequest { UserId = Guid.NewGuid() }));
        await Assert.ThrowsAsync<NotSupportedException>(() => gateway.InitiateTokenizationAsync(new TokenizationRequest { UserId = Guid.NewGuid() }));
        Assert.Empty(handler.Requests);
    }

    private static TabadulGateway CreateTabadulGateway(HttpClient client) => new(client,
        Options.Create(new TabadulOptions
        {
            BaseUrl = "https://epg.test/", Username = "test-user", Password = "test-password",
            Currency = "368", AmountMultiplier = 1000, ReturnUrl = "https://store.test/return"
        }), NullLogger<TabadulGateway>.Instance);

    private static Order NewTabadulOrder(Guid userId)
    {
        var order = new Order
        {
            Id = Guid.NewGuid(), UserId = userId, OrderNumber = Order.GenerateNumber(),
            Currency = "IQD", Status = OrderStatus.Pending, CreatedAt = DateTime.UtcNow
        };
        order.AddOrIncrementItem(new Product
        {
            Id = Guid.NewGuid(), Title = "Card", Price = 10_000, Currency = "IQD",
            BrandId = Guid.NewGuid(), PlatformId = Guid.NewGuid()
        }, 1);
        return order;
    }

    private sealed class TabadulSequenceHandler(Func<string, (HttpStatusCode Status, string Body)> respond) : HttpMessageHandler
    {
        public List<(string Path, Dictionary<string, string> Form)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath;
            var form = QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(cancellationToken))
                .ToDictionary(pair => pair.Key, pair => pair.Value.ToString());
            Requests.Add((path, form));
            var response = respond(path);
            return new HttpResponseMessage(response.Status) { Content = new StringContent(response.Body) };
        }
    }
}
