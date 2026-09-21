using System.Net;
using System.Text.Json;
using Hassa_Backend.Controllers;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.Payments.QiCard;
using Hassa_Backend.Services.Fulfillment;
using Hassa_Backend.Services.Payments;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Hassa_Backend.Tests.Payments;

public sealed partial class UserPaymentMethodServiceTests
{
    [Theory]
    [InlineData("EXPIRED", false, PaymentStatus.Failed)]
    [InlineData("expired", false, PaymentStatus.Failed)]
    [InlineData("CREATED", false, PaymentStatus.Pending)]
    [InlineData("UNKNOWN", false, PaymentStatus.Pending)]
    [InlineData("SUCCESS", false, PaymentStatus.Paid)]
    [InlineData("SUCCESS", true, PaymentStatus.Failed)]
    public async Task QiCard_verification_handles_expiry_without_accepting_unpaid_states(
        string providerStatus, bool canceled, PaymentStatus expected)
    {
        using var client = new HttpClient(new QiCardStatusHandler(JsonSerializer.Serialize(new
        {
            paymentId = "qi-payment", status = providerStatus, canceled, amount = 1.000m, currency = "IQD"
        })));

        var result = await CreateQiCardStatusGateway(client).VerifyAsync("qi-payment");

        Assert.Equal(expected, result.Status);
        if (providerStatus.Equals("EXPIRED", StringComparison.OrdinalIgnoreCase))
        {
            Assert.Equal("QiCard payment expired.", result.Error);
            Assert.Equal("PAYMENT_EXPIRED", result.ErrorCode);
        }
        else
            Assert.Null(result.ErrorCode);
    }

    [Fact]
    public async Task QiCard_expired_confirmation_returns_conflict_and_records_failure_once()
    {
        await using var fixture = CreateFixture();
        var order = NewQiCardVerificationOrder();
        ConfigureCurrentUser(order.UserId);
        var payment = new Payment
        {
            Id = Guid.NewGuid(), OrderId = order.Id, Provider = PaymentProvider.QiCard,
            ProviderReference = "qi-payment", PaymentStatus = PaymentStatus.Pending, Amount = 1, Currency = "IQD"
        };
        order.PaymentId = payment.Id;
        fixture.Context.Orders.Add(order);
        fixture.Context.Payments.Add(payment);
        await fixture.Context.SaveChangesAsync();
        using var client = new HttpClient(new QiCardStatusHandler(ExpiredQiCardResponse));
        var payments = new PaymentGatewayService(fixture.UnitOfWork,
            new PaymentGatewayFactory([CreateQiCardStatusGateway(client)]), fixture.Service,
            new NoDeliveryDispatchService(), NullLogger<PaymentGatewayService>.Instance);
        var fulfillment = new FulfillmentService(fixture.UnitOfWork, payments,
            new UnusedLikeCardService(), new UnusedCardsService(), new NoCartReservationService(),
            new NoDeliveryDispatchService(), new EphemeralDataProtectionProvider(), NullLogger<FulfillmentService>.Instance);
        var controller = new CheckoutController(null!, fulfillment);

        var response = Assert.IsType<ObjectResult>(await controller.Confirm(
            new ConfirmPaymentRequest { PaymentId = payment.Id }, CancellationToken.None));

        Assert.Equal(409, response.StatusCode);
        var body = Assert.IsType<BaseResponse<FulfillmentResponse>>(response.Value);
        Assert.False(body.IsSuccess);
        Assert.Equal("Payment expired.", body.Message);
        Assert.Equal(PaymentStatus.Failed, body.Data!.PaymentStatus);
        Assert.Equal("PAYMENT_EXPIRED", body.Data.ErrorCode);
        Assert.False(body.Data.Fulfilled);
        Assert.False(body.Data.CanRetry);
        Assert.Empty(body.Data.Cards);
        Assert.Equal(PaymentStatus.Failed, (await fixture.Context.Payments.SingleAsync()).PaymentStatus);
        Assert.Equal("QiCard payment expired.", (await fixture.Context.Payments.SingleAsync()).ErrorMessage);
        Assert.Equal(OrderStatus.Draft, (await fixture.Context.Orders.SingleAsync()).Status);
        Assert.Null((await fixture.Context.Orders.SingleAsync()).PaymentId);
        Assert.Single(await fixture.Context.OrderItems.ToListAsync());

        // Background verification may encounter the same expired attempt again.
        await payments.VerifyPaymentAsync(payment.Id);
        Assert.Single(await fixture.Context.PaymentTransactions.Where(t => t.Status == PaymentTransactionStatus.Failed).ToListAsync());
        Assert.Empty(await fixture.Context.Set<PaymentPaidWebhookEvent>().ToListAsync());
    }

    [Fact]
    public async Task QiCard_expired_response_does_not_downgrade_an_already_paid_payment()
    {
        await using var fixture = CreateFixture();
        var order = NewQiCardVerificationOrder();
        order.Status = OrderStatus.Confirmed;
        order.PaymentStatus = PaymentStatus.Paid;
        ConfigureCurrentUser(order.UserId);
        var payment = new Payment
        {
            Id = Guid.NewGuid(), OrderId = order.Id, Provider = PaymentProvider.QiCard,
            ProviderReference = "qi-payment", PaymentStatus = PaymentStatus.Paid, Amount = 1, Currency = "IQD"
        };
        order.PaymentId = payment.Id;
        fixture.Context.Orders.Add(order);
        fixture.Context.Payments.Add(payment);
        await fixture.Context.SaveChangesAsync();
        using var client = new HttpClient(new QiCardStatusHandler(ExpiredQiCardResponse));
        var payments = new PaymentGatewayService(fixture.UnitOfWork,
            new PaymentGatewayFactory([CreateQiCardStatusGateway(client)]), fixture.Service,
            new NoDeliveryDispatchService(), NullLogger<PaymentGatewayService>.Instance);

        var result = await payments.VerifyPaymentAsync(payment.Id);

        Assert.Equal(PaymentStatus.Paid, result.Status);
        Assert.Null(result.Error);
        Assert.Null(result.ErrorCode);
        Assert.Equal(PaymentStatus.Paid, (await fixture.Context.Payments.SingleAsync()).PaymentStatus);
        Assert.Equal(OrderStatus.Confirmed, (await fixture.Context.Orders.SingleAsync()).Status);
        Assert.Equal(payment.Id, (await fixture.Context.Orders.SingleAsync()).PaymentId);
        Assert.Empty(await fixture.Context.PaymentTransactions.ToListAsync());
    }

    private static Order NewQiCardVerificationOrder()
    {
        var product = new Product { Id = Guid.NewGuid(), Title = "Test item", Price = 1, Currency = "IQD" };
        var item = OrderItem.FromProduct(product, 1);
        item.Product = product;
        var order = new Order
        {
            Id = Guid.NewGuid(), UserId = Guid.NewGuid(), Status = OrderStatus.Pending,
            PaymentStatus = PaymentStatus.Pending, Currency = "IQD", OrderItems = [item]
        };
        order.RecalculateTotals();
        return order;
    }

    private const string ExpiredQiCardResponse = """
        {"requestId":"qi-request","paymentId":"qi-payment","status":"EXPIRED","canceled":false,
        "amount":1.000,"currency":"IQD","creationDate":"2026-09-21T21:01:35",
        "withoutAuthenticate":false,"appChannel":false,"additionalInfo":{}}
        """;

    private static QiCardGateway CreateQiCardStatusGateway(HttpClient client) => new(client,
        Options.Create(new QiCardOptions { BaseUrl = "https://provider/api/v1/", TerminalId = "test-terminal" }),
        NullLogger<QiCardGateway>.Instance);

    private sealed class QiCardStatusHandler(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("/api/v1/payment/qi-payment/status", request.RequestUri!.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        }
    }
}
