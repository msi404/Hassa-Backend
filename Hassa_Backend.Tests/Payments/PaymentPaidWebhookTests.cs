using System.Net;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Hassa_Backend.Controllers;
using Hassa_Backend.Data;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Services.Payments;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Hassa_Backend.Tests.Payments;

public sealed partial class UserPaymentMethodServiceTests
{
    [Fact]
    public async Task Unclaimed_bein_postgres_query_does_not_compare_jsonb_to_empty_text()
    {
        var capture = new CaptureUnclaimedSql();
        var options = new DbContextOptionsBuilder<AppData>()
            .UseNpgsql("Host=127.0.0.1;Database=not_used;Username=not_used")
            .AddInterceptors(new SuppressDatabaseConnection(), capture)
            .Options;
        await using var context = new AppData(options);
        var fixture = new TestFixture(context, new TestUnitOfWork(context), null!);
        ConfigureCurrentUser(Guid.NewGuid());

        // Exercise the actual service query through Npgsql translation, with database I/O suppressed.
        await Assert.ThrowsAsync<UnclaimedSqlCapturedException>(() =>
            CreateBeinService(fixture, null!, null!).GetUnclaimedSubscriptionsAsync());

        Assert.Contains("\"BeinSubscriptionJson\" IS NULL", capture.Sql);
        Assert.DoesNotContain("\"BeinSubscriptionJson\" = ''", capture.Sql);
    }

    private sealed class UnclaimedSqlCapturedException : Exception;

    private sealed class SuppressDatabaseConnection : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result,
            CancellationToken cancellationToken = default)
            => ValueTask.FromResult(InterceptionResult.Suppress());
    }

    private sealed class CaptureUnclaimedSql : DbCommandInterceptor
    {
        public string Sql { get; private set; } = string.Empty;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Sql = command.CommandText;
            throw new UnclaimedSqlCapturedException();
        }
    }

    [Fact]
    public async Task Paid_webhook_is_created_for_synchronous_payment_success()
    {
        await using var fixture = CreateFixture();
        var item = await SeedBeinItem(fixture, pendingRecord: false);
        item.Order.Status = OrderStatus.Pending;
        item.Order.PaymentStatus = PaymentStatus.Pending;
        await fixture.Context.SaveChangesAsync();
        ConfigureCurrentUser(item.Order.UserId);
        var service = new PaymentGatewayService(fixture.UnitOfWork,
            new PaymentGatewayFactory([new FakeTokenizingGateway(PaymentStatus.Paid)]), fixture.Service,
            new NoDeliveryDispatchService(), NullLogger<PaymentGatewayService>.Instance);

        var payment = await service.InitiatePaymentAsync(item.OrderId, PaymentProvider.QiCard);

        var message = await fixture.Context.PaymentPaidWebhookEvents.SingleAsync();
        Assert.Equal(payment.PaymentId, message.Id);
        Assert.Null(message.DeliveredAt);
        Assert.Equal(0, message.Attempts);
        Assert.Single(await fixture.Context.BeinConnectSubscriptions.ToListAsync());
    }

    [Theory]
    [InlineData(PaymentStatus.Pending)]
    [InlineData(PaymentStatus.Failed)]
    public async Task Unpaid_payment_does_not_queue_webhook(PaymentStatus status)
    {
        await using var fixture = CreateFixture();
        var item = await SeedBeinItem(fixture, pendingRecord: false);
        item.Order.Status = OrderStatus.Pending;
        item.Order.PaymentStatus = PaymentStatus.Pending;
        await fixture.Context.SaveChangesAsync();
        ConfigureCurrentUser(item.Order.UserId);
        var service = new PaymentGatewayService(fixture.UnitOfWork,
            new PaymentGatewayFactory([new FakeTokenizingGateway(status)]), fixture.Service,
            new NoDeliveryDispatchService(), NullLogger<PaymentGatewayService>.Instance);

        await service.InitiatePaymentAsync(item.OrderId, PaymentProvider.QiCard);

        Assert.Empty(await fixture.Context.PaymentPaidWebhookEvents.ToListAsync());
    }

    [Fact]
    public async Task Paid_webhook_retries_after_failure_and_signs_the_same_event_after_restart()
    {
        await using var fixture = CreateFixture();
        var message = new PaymentPaidWebhookEvent
        {
            Id = Guid.NewGuid(), Payload = """{"eventType":"payment.paid","status":"Paid"}""",
            NextAttemptAt = DateTime.UtcNow.AddSeconds(-1)
        };
        fixture.Context.PaymentPaidWebhookEvents.Add(message);
        await fixture.Context.SaveChangesAsync();
        var handler = new WebhookHandler(HttpStatusCode.ServiceUnavailable, HttpStatusCode.NoContent);
        using var client = new HttpClient(handler);
        var settings = new PaymentPaidWebhookOptions
        {
            Enabled = true, Url = "https://frontend.example/hooks/payment-paid",
            SigningSecret = "test-secret-with-at-least-32-characters"
        };
        var dispatcher = WebhookDispatcher(fixture, client, settings);

        await dispatcher.DispatchPendingAsync();
        Assert.Equal(1, message.Attempts);
        Assert.Null(message.DeliveredAt);
        Assert.Equal(503, message.LastStatusCode);
        Assert.True(message.NextAttemptAt > DateTime.UtcNow);
        await dispatcher.DispatchPendingAsync();
        Assert.Single(handler.Requests);

        message.NextAttemptAt = DateTime.UtcNow.AddSeconds(-1);
        await fixture.Context.SaveChangesAsync();
        fixture.Context.ChangeTracker.Clear();
        await WebhookDispatcher(fixture, client, settings).DispatchPendingAsync();
        var delivered = await fixture.Context.PaymentPaidWebhookEvents.SingleAsync();
        Assert.NotNull(delivered.DeliveredAt);
        Assert.Equal(2, delivered.Attempts);
        Assert.Equal(204, delivered.LastStatusCode);
        await WebhookDispatcher(fixture, client, settings).DispatchPendingAsync();
        Assert.Equal(2, handler.Requests.Count);

        foreach (var request in handler.Requests)
        {
            Assert.Equal(message.Payload, request.Body);
            Assert.Equal(message.Id.ToString(), request.EventId);
            Assert.Equal(settings.Url, request.Url);
            var expected = Convert.ToHexString(HMACSHA256.HashData(
                Encoding.UTF8.GetBytes(settings.SigningSecret),
                Encoding.UTF8.GetBytes($"{request.Timestamp}.{request.Body}"))).ToLowerInvariant();
            Assert.Equal($"sha256={expected}", request.Signature);
        }
    }

    [Fact]
    public async Task Paid_webhook_network_failure_is_persisted_and_disabled_delivery_does_not_send()
    {
        await using var fixture = CreateFixture();
        var message = new PaymentPaidWebhookEvent { Id = Guid.NewGuid(), Payload = "{}", NextAttemptAt = DateTime.UtcNow };
        fixture.Context.PaymentPaidWebhookEvents.Add(message);
        await fixture.Context.SaveChangesAsync();
        var handler = new WebhookHandler { ThrowNetworkError = true };
        using var client = new HttpClient(handler);
        var settings = new PaymentPaidWebhookOptions
        {
            Url = "https://frontend.example/hooks/payment-paid", SigningSecret = "test-secret-with-at-least-32-characters"
        };
        await WebhookDispatcher(fixture, client, settings).DispatchPendingAsync();
        Assert.Empty(handler.Requests);
        Assert.Equal(0, message.Attempts);

        settings.Enabled = true;
        await WebhookDispatcher(fixture, client, settings).DispatchPendingAsync();
        Assert.Single(handler.Requests);
        Assert.Equal(1, message.Attempts);
        Assert.Null(message.DeliveredAt);
        Assert.Null(message.LastStatusCode);
        Assert.True(message.NextAttemptAt > DateTime.UtcNow);
    }

    [Fact]
    public async Task Unclaimed_bein_endpoint_returns_false_for_empty_result()
    {
        await using var fixture = CreateFixture();
        ConfigureCurrentUser(Guid.NewGuid());
        var controller = new BeinController(CreateBeinService(fixture, null!, null!));

        var response = Assert.IsType<OkObjectResult>(await controller.GetUnclaimedSubscriptions(default));
        var body = Assert.IsType<BaseResponse<object>>(response.Value);
        Assert.True(body.IsSuccess);
        Assert.False(Assert.IsType<bool>(body.Data));
    }

    [Fact]
    public async Task Unclaimed_bein_endpoint_returns_only_owned_paid_unclaimed_records()
    {
        await using var fixture = CreateFixture();
        var mine = await SeedBeinItem(fixture);
        var other = await SeedBeinItem(fixture);
        ConfigureCurrentUser(mine.Order.UserId);
        var controller = new BeinController(CreateBeinService(fixture, null!, null!));

        var response = Assert.IsType<OkObjectResult>(await controller.GetUnclaimedSubscriptions(default));
        var data = Assert.IsAssignableFrom<IReadOnlyList<BeinConnectSubscriptionDTO>>(
            Assert.IsType<BaseResponse<object>>(response.Value).Data);
        Assert.Equal(mine.Id, Assert.Single(data).OrderItemId);
        Assert.DoesNotContain(other.Id.ToString(), JsonSerializer.Serialize(data));
        Assert.DoesNotContain("internal-plan", JsonSerializer.Serialize(data));
    }

    [Theory]
    [InlineData("claimed")]
    [InlineData("pending")]
    [InlineData("refunded")]
    [InlineData("cancelled")]
    [InlineData("legacy-activated")]
    [InlineData("deleted")]
    public async Task Unclaimed_bein_endpoint_excludes_unavailable_records(string state)
    {
        await using var fixture = CreateFixture();
        var item = await SeedBeinItem(fixture);
        ConfigureCurrentUser(item.Order.UserId);
        switch (state)
        {
            case "claimed": item.BeinConnectSubscription!.IsClaimed = true; break;
            case "pending": item.Order.PaymentStatus = PaymentStatus.Pending; break;
            case "refunded": item.Order.PaymentStatus = PaymentStatus.Refunded; break;
            case "cancelled": item.Order.Status = OrderStatus.Cancelled; break;
            case "legacy-activated": item.BeinSubscriptionJson = "{}"; break;
            case "deleted": item.BeinConnectSubscription!.IsDeleted = true; break;
        }
        await fixture.Context.SaveChangesAsync();

        Assert.Empty(await CreateBeinService(fixture, null!, null!).GetUnclaimedSubscriptionsAsync());
    }

    private static PaymentPaidWebhookDispatcher WebhookDispatcher(
        TestFixture fixture, HttpClient client, PaymentPaidWebhookOptions options)
        => new(fixture.Context, fixture.UnitOfWork, client, Options.Create(options),
            NullLogger<PaymentPaidWebhookDispatcher>.Instance);

    private sealed class WebhookHandler(params HttpStatusCode[] statuses) : HttpMessageHandler
    {
        public bool ThrowNetworkError { get; init; }
        public List<(string Body, string EventId, string Timestamp, string Signature, string Url)> Requests { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((await request.Content!.ReadAsStringAsync(cancellationToken),
                request.Headers.GetValues("X-Hassa-Event-Id").Single(),
                request.Headers.GetValues("X-Hassa-Timestamp").Single(),
                request.Headers.GetValues("X-Hassa-Signature").Single(), request.RequestUri!.ToString()));
            if (ThrowNetworkError) throw new HttpRequestException("Receiver unavailable");
            return new HttpResponseMessage(statuses[Requests.Count - 1]);
        }
    }
}
