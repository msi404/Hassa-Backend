using System.Net;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Deliveries;
using Hassa_Backend.Services.Fulfillment;
using Hassa_Backend.Services.Payments;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Hassa_Backend.Tests.Payments;

public sealed partial class UserPaymentMethodServiceTests
{
    [Theory]
    [InlineData("""{"OrderStatus":"2","Amount":10000000,"ErrorCode":0}""")]
    [InlineData("""{"OrderStatus":2,"Amount":"10000000","ErrorCode":"0"}""")]
    [InlineData("""{"orderStatus":"2","amount":"10000000","errorCode":"0"}""")]
    public async Task Tabadul_confirm_accepts_numeric_strings_and_persists_payment_once(string statusResponse)
    {
        await using var fixture = CreateFixture();
        var order = NewTabadulOrder(Guid.NewGuid());
        ConfigureCurrentUser(order.UserId);
        // A non-card product isolates payment confirmation from external card issuance.
        var product = new Hassa_Backend.Models.Entities.Store.Product
        {
            Id = order.OrderItems.Single().ProductId, Title = "Device", Price = 10000, Currency = "IQD",
            Source = ProductSource.LikeCard, ProductType = ProductType.Device,
            BrandId = Guid.NewGuid(), PlatformId = Guid.NewGuid()
        };
        order.OrderItems.Single().Product = product;
        fixture.Context.Orders.Add(order);
        await fixture.Context.SaveChangesAsync();
        using var handler = new TabadulSequenceHandler(path => path switch
        {
            "/register.do" => (HttpStatusCode.OK, TabadulRegistration),
            "/getOrderStatus.do" => (HttpStatusCode.OK, statusResponse),
            "/getOrderStatusExtended.do" => (HttpStatusCode.ServiceUnavailable, "unavailable"),
            _ => throw new InvalidOperationException("Unexpected endpoint")
        });
        using var client = new HttpClient(handler);
        var gateway = new PaymentGatewayService(fixture.UnitOfWork,
            new PaymentGatewayFactory([CreateTabadulGateway(client)]), fixture.Service,
            new NoDeliveryDispatchService(), NullLogger<PaymentGatewayService>.Instance);
        var initiated = await gateway.InitiatePaymentAsync(order.Id, PaymentProvider.Tabadul);
        var fulfillment = new FulfillmentService(fixture.UnitOfWork, gateway,
            new UnusedLikeCardService(), new UnusedCardsService(), new NoCartReservationService(),
            new NoDeliveryDispatchService(), new EphemeralDataProtectionProvider(), NullLogger<FulfillmentService>.Instance);

        var result = await fulfillment.ConfirmAndFulfillAsync(initiated.PaymentId);
        Assert.Equal(PaymentStatus.Paid, result.PaymentStatus);
        Assert.True(result.Fulfilled);
        Assert.Null(result.Error);
        await fulfillment.ConfirmAndFulfillAsync(initiated.PaymentId);
        Assert.Equal(PaymentStatus.Paid, (await fixture.Context.Payments.SingleAsync()).PaymentStatus);
        Assert.Equal(PaymentStatus.Paid, (await fixture.Context.Orders.SingleAsync()).PaymentStatus);
        Assert.Single(await fixture.Context.PaymentTransactions.Where(x => x.Status == PaymentTransactionStatus.Succeeded).ToListAsync());
        Assert.Single(handler.Requests.Where(x => x.Path == "/register.do"));
    }

    [Theory]
    [InlineData("""{"OrderStatus":"0","ErrorCode":"0"}""", PaymentStatus.Pending)]
    [InlineData("""{"OrderStatus":"5","ErrorCode":"0"}""", PaymentStatus.Pending)]
    [InlineData("""{"OrderStatus":"7","ErrorCode":"0"}""", PaymentStatus.Pending)]
    [InlineData("""{"OrderStatus":"3","ErrorCode":"0"}""", PaymentStatus.Failed)]
    [InlineData("""{"OrderStatus":"4","ErrorCode":"0"}""", PaymentStatus.Refunded)]
    [InlineData("""{"OrderStatus":"6","ErrorCode":"0"}""", PaymentStatus.Failed)]
    [InlineData("""{"OrderStatus":"2","ErrorCode":"5"}""", PaymentStatus.Pending)]
    [InlineData("""{"OrderStatus":"paid","ErrorCode":"0"}""", PaymentStatus.Pending)]
    [InlineData("""{"OrderStatus":true,"ErrorCode":"0"}""", PaymentStatus.Pending)]
    public async Task Tabadul_numeric_string_support_does_not_accept_unpaid_or_invalid_responses(
        string body, PaymentStatus expected)
    {
        using var handler = new TabadulSequenceHandler(_ => (HttpStatusCode.OK, body));
        using var client = new HttpClient(handler);
        var result = await CreateTabadulGateway(client).VerifyAsync("epg-order");
        Assert.Equal(expected, result.Status);
        Assert.Null(result.Token);
        Assert.Single(handler.Requests);
    }

    [Theory]
    [InlineData(503, "unavailable", true)]
    [InlineData(200, "not-json", true)]
    [InlineData(200, """{"ErrorCode":0}""", true)]
    [InlineData(200, """{"OrderStatus":99,"ErrorCode":0}""", true)]
    [InlineData(200, """{"OrderStatus":2,"ErrorCode":5,"ErrorMessage":"internal-provider-detail"}""", true)]
    [InlineData(200, """{"OrderStatus":0,"ErrorCode":0}""", false)]
    public async Task Tabadul_confirm_distinguishes_verification_errors_from_genuine_pending_payments(
        int httpStatus, string body, bool verificationUnavailable)
    {
        await using var fixture = CreateFixture();
        var order = NewTabadulOrder(Guid.NewGuid());
        ConfigureCurrentUser(order.UserId);
        var payment = new Payment
        {
            Id = Guid.NewGuid(), OrderId = order.Id, Provider = PaymentProvider.Tabadul,
            ProviderReference = "epg-order", PaymentStatus = PaymentStatus.Pending,
            Amount = order.TotalAmount, Currency = order.Currency
        };
        order.PaymentId = payment.Id;
        fixture.Context.Orders.Add(order);
        fixture.Context.Payments.Add(payment);
        await fixture.Context.SaveChangesAsync();
        using var handler = new TabadulSequenceHandler(_ => ((HttpStatusCode)httpStatus, body));
        using var client = new HttpClient(handler);
        var gateway = new PaymentGatewayService(fixture.UnitOfWork,
            new PaymentGatewayFactory([CreateTabadulGateway(client)]), fixture.Service,
            new NoDeliveryDispatchService(), NullLogger<PaymentGatewayService>.Instance);
        var fulfillment = new FulfillmentService(fixture.UnitOfWork, gateway,
            new UnusedLikeCardService(), new UnusedCardsService(), new NoCartReservationService(),
            new NoDeliveryDispatchService(), new EphemeralDataProtectionProvider(), NullLogger<FulfillmentService>.Instance);

        var result = await fulfillment.ConfirmAndFulfillAsync(payment.Id);

        Assert.False(result.Fulfilled);
        Assert.Equal(PaymentStatus.Pending, result.PaymentStatus);
        Assert.True(result.CanRetry);
        Assert.Equal(verificationUnavailable ? FulfillmentResponse.PaymentVerificationUnavailableErrorCode : null, result.ErrorCode);
        Assert.Equal(verificationUnavailable
            ? "Payment status could not be verified. Please retry confirmation for this payment."
            : "Payment is not completed.", result.Error);
        Assert.DoesNotContain("internal-provider-detail", result.Error!);
        Assert.Empty(await fixture.Context.PaymentTransactions.ToListAsync());
    }

    [Fact]
    public async Task Tabadul_extended_binding_lookup_accepts_quoted_numeric_fields()
    {
        using var handler = new TabadulSequenceHandler(path => (HttpStatusCode.OK, path == "/getOrderStatus.do"
            ? """{"OrderStatus":2}"""
            : """{"orderStatus":"2","amount":"10000000","errorCode":0,"bindingInfo":{"bindingId":"saved-binding"}}"""));
        using var client = new HttpClient(handler);
        var result = await CreateTabadulGateway(client).VerifyAsync("epg-order");
        Assert.Equal(PaymentStatus.Paid, result.Status);
        Assert.Equal("saved-binding", result.Token);
    }
}
