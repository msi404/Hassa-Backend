using Hassa_Backend.Data;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Repositories;
using Hassa_Backend.Services.Payments;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Models.Payments.QiCard;
using Hassa_Backend.Validators.Payments;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Text.Json;
using Xunit;

namespace Hassa_Backend.Tests.Payments;

public sealed class UserPaymentMethodServiceTests
{
    [Fact]
    public void QiCard_saved_method_charge_is_not_marked_as_recurring()
    {
        var json = JsonSerializer.Serialize(new QiCardChargeTokenRequest
        {
            RequestId = Guid.NewGuid().ToString(),
            Amount = 1_000,
            WithoutAuthenticate = true,
            PaymentData = new QiCardTokenPaymentData { PaymentToken = "saved-token" }
        });

        using var document = JsonDocument.Parse(json);
        Assert.False(document.RootElement.GetProperty("recurrent").GetBoolean());
        Assert.True(document.RootElement.GetProperty("withoutAuthenticate").GetBoolean());
    }

    [Fact]
    public async Task QiCard_pay_and_save_requests_a_non_recurring_token()
    {
        var handler = new CapturingHandler(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"paymentId":"provider-payment","status":"CREATED","canceled":false,"formUrl":"https://provider/form"}""",
                System.Text.Encoding.UTF8,
                "application/json")
        });
        var gateway = new QiCardGateway(
            new HttpClient(handler),
            Options.Create(new QiCardOptions
            {
                BaseUrl = "https://provider/api/v1/",
                TerminalId = "terminal",
                Username = "user",
                Password = "password",
                FinishPaymentUrl = "https://frontend/result",
                NotificationUrl = "https://backend/callback",
                DefaultTokenType = "NON_RECUR"
            }),
            NullLogger<QiCardGateway>.Instance);

        var result = await gateway.InitiateAsync(new InitiatePaymentRequest
        {
            OrderId = Guid.NewGuid(),
            Amount = 1_000,
            SavePaymentMethod = true
        });

        Assert.Equal(PaymentStatus.Pending, result.Status);
        using var document = JsonDocument.Parse(handler.RequestBody!);
        Assert.True(document.RootElement.GetProperty("needPaymentToken").GetBoolean());
        Assert.Equal("NON_RECUR", document.RootElement.GetProperty("tokenType").GetString());
    }

    [Fact]
    public void Tokenization_request_requires_an_absolute_http_return_url()
    {
        var validator = new TokenizeRequestDtoValidator();

        Assert.False(validator.Validate(new TokenizeRequestDto
        {
            Provider = PaymentProvider.QiCard,
            ReturnUrl = "not-a-url"
        }).IsValid);
        Assert.True(validator.Validate(new TokenizeRequestDto
        {
            Provider = PaymentProvider.QiCard,
            ReturnUrl = "http://localhost:5173/payment-methods/result"
        }).IsValid);
    }

    [Fact]
    public async Task Verified_token_activates_the_same_pending_row_and_is_encrypted()
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        var methodId = Guid.NewGuid();
        var legacyCreatedAt = DateTime.SpecifyKind(DateTime.UtcNow.AddMinutes(-5), DateTimeKind.Unspecified);
        fixture.Context.UserPaymentMethods.Add(new UserPaymentMethod
        {
            Id = methodId,
            UserId = userId,
            PaymentType = PaymentType.CreditCard,
            Provider = PaymentProvider.QiCard,
            Status = UserPaymentMethodStatus.Pending,
            ProviderReference = "provider-payment-id",
            CreatedAt = legacyCreatedAt
        });
        await fixture.Context.SaveChangesAsync();

        var gatewayExpiry = DateTime.SpecifyKind(DateTime.UtcNow.AddYears(2), DateTimeKind.Unspecified);
        var returnedId = await fixture.Service.UpsertVerifiedTokenAsync(
            userId,
            PaymentProvider.QiCard,
            "8582",
            "MASTER_CARD",
            "provider-secret-token",
            "UNAUTH",
            gatewayExpiry,
            "provider-payment-id",
            methodId);
        await fixture.UnitOfWork.SaveChangesAsync();

        var saved = await fixture.Context.UserPaymentMethods.SingleAsync();
        Assert.Equal(methodId, returnedId);
        Assert.Equal(UserPaymentMethodStatus.Active, saved.Status);
        Assert.Equal("8582", saved.LastFour);
        Assert.Equal("MASTER_CARD", saved.CardBrand);
        Assert.True(saved.IsDefault);
        Assert.NotEqual("provider-secret-token", saved.Token);
        Assert.StartsWith("hassa-dp:v1:", saved.Token);
        Assert.Equal(64, saved.TokenFingerprint?.Length);
        Assert.Equal(DateTimeKind.Utc, saved.CreatedAt?.Kind);
        Assert.Equal(legacyCreatedAt, saved.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, saved.TokenExpiresAt?.Kind);
        Assert.Equal(gatewayExpiry, saved.TokenExpiresAt);

        var decrypted = await fixture.Service.GetDecryptedTokenAsync(userId, methodId);
        Assert.Equal("provider-secret-token", decrypted.Token);
        Assert.Equal(PaymentProvider.QiCard, decrypted.Provider);
    }

    [Fact]
    public async Task List_returns_only_active_unexpired_methods()
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        fixture.Context.UserPaymentMethods.AddRange(
            Method(userId, UserPaymentMethodStatus.Active, "active", DateTime.UtcNow.AddDays(1)),
            Method(userId, UserPaymentMethodStatus.Pending, "", null),
            Method(userId, UserPaymentMethodStatus.Failed, "", null),
            Method(userId, UserPaymentMethodStatus.Active, "expired", DateTime.UtcNow.AddMinutes(-1)));
        await fixture.Context.SaveChangesAsync();

        var methods = await fixture.Service.GetForUserAsync(userId);

        var method = Assert.Single(methods);
        Assert.Equal("1111", method.LastFour);
    }

    [Fact]
    public async Task Deleting_the_default_promotes_the_newest_usable_method()
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        var original = Method(userId, UserPaymentMethodStatus.Active, "first", null, isDefault: true);
        original.CreatedAt = DateTime.UtcNow.AddDays(-1);
        var replacement = Method(userId, UserPaymentMethodStatus.Active, "second", null);
        replacement.CreatedAt = DateTime.UtcNow;
        fixture.Context.UserPaymentMethods.AddRange(original, replacement);
        await fixture.Context.SaveChangesAsync();

        await fixture.Service.DeleteAsync(userId, original.Id);

        var visible = await fixture.Context.UserPaymentMethods.SingleAsync();
        Assert.Equal(replacement.Id, visible.Id);
        Assert.True(visible.IsDefault);
        var deleted = await fixture.Context.UserPaymentMethods.IgnoreQueryFilters()
            .SingleAsync(m => m.Id == original.Id);
        Assert.True(deleted.IsDeleted);
    }

    [Fact]
    public async Task Saving_the_same_legacy_token_replaces_the_old_row_without_creating_a_duplicate()
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        var oldId = await fixture.Service.UpsertVerifiedTokenAsync(
            userId,
            PaymentProvider.QiCard,
            "8582",
            "MASTER_CARD",
            "same-provider-token",
            providerReference: "old-provider-reference");
        await fixture.UnitOfWork.SaveChangesAsync();

        var old = await fixture.Context.UserPaymentMethods.SingleAsync(m => m.Id == oldId);
        old.TokenFingerprint = null; // Simulate a row created before fingerprint support.
        await fixture.Context.SaveChangesAsync();

        var pending = new UserPaymentMethod
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            PaymentType = PaymentType.CreditCard,
            Provider = PaymentProvider.QiCard,
            Status = UserPaymentMethodStatus.Pending,
            ProviderReference = "new-provider-reference"
        };
        fixture.Context.UserPaymentMethods.Add(pending);
        await fixture.Context.SaveChangesAsync();

        await fixture.Service.UpsertVerifiedTokenAsync(
            userId,
            PaymentProvider.QiCard,
            "8582",
            "MASTER_CARD",
            "same-provider-token",
            providerReference: "new-provider-reference",
            pendingPaymentMethodId: pending.Id);
        await fixture.UnitOfWork.SaveChangesAsync();

        var visible = await fixture.Context.UserPaymentMethods.SingleAsync();
        Assert.Equal(pending.Id, visible.Id);
        Assert.True(visible.IsDefault);
        Assert.Equal("new-provider-reference", visible.ProviderReference);
        Assert.Equal(2, await fixture.Context.UserPaymentMethods.IgnoreQueryFilters().CountAsync());
    }

    private static UserPaymentMethod Method(
        Guid userId,
        UserPaymentMethodStatus status,
        string token,
        DateTime? expiresAt,
        bool isDefault = false) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        PaymentType = PaymentType.CreditCard,
        Provider = PaymentProvider.QiCard,
        Status = status,
        Token = token,
        LastFour = "1111",
        TokenExpiresAt = expiresAt,
        IsDefault = isDefault,
        CreatedAt = DateTime.UtcNow
    };

    private static TestFixture CreateFixture()
    {
        var options = new DbContextOptionsBuilder<AppData>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var context = new AppData(options);
        var unitOfWork = new TestUnitOfWork(context);
        var service = new UserPaymentMethodService(unitOfWork, new EphemeralDataProtectionProvider());
        return new TestFixture(context, unitOfWork, service);
    }

    private sealed record TestFixture(
        AppData Context,
        TestUnitOfWork UnitOfWork,
        UserPaymentMethodService Service) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Context.DisposeAsync();
    }

    private sealed class CapturingHandler(HttpResponseMessage response) : HttpMessageHandler
    {
        public string? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            return response;
        }
    }

    private sealed class TestUnitOfWork(AppData context) : IUnitOfWork
    {
        public IUserPaymentMethodRepository UserPaymentMethod { get; } = new UserPaymentMethodRepository(context);
        public IOrderRepository Order => null!;
        public IOrderItemRepository OrderItem => null!;
        public IPaymentRepository Payment => null!;
        public IPaymentTransactionRepository PaymentTransaction => null!;
        public IDeliveryRepository Delivery => null!;
        public IProvinceRepository Province => null!;
        public IRegionRepository Region => null!;
        public IClientAddressRepository ClientAddress => null!;
        public IBrandRepository Brand => null!;
        public IBannerRepository Banner => null!;
        public IPlatformRepository Platform => null!;
        public IPlatformTypeRepository PlatformType => null!;
        public ICardsRegionRepository CardsRegion => null!;
        public IPromotionRepository Promotion => null!;
        public IProductRepository Product => null!;
        public ICardIssuanceRepository CardIssuance => null!;
        public IOfferRepository Offer => null!;
        public IOfferItemRepository OfferItem => null!;

        public IRepositoryBase<T> Repository<T>() where T : class =>
            typeof(T) == typeof(UserPaymentMethod)
                ? (IRepositoryBase<T>)(object)UserPaymentMethod
                : throw new InvalidOperationException();

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
            context.SaveChangesAsync(cancellationToken);

        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public async Task CommitTransactionAsync(CancellationToken cancellationToken = default) =>
            await context.SaveChangesAsync(cancellationToken);
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public async Task ExecuteInTransactionAsync(
            Func<CancellationToken, Task> action,
            CancellationToken cancellationToken = default)
        {
            await action(cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<TResult> ExecuteInTransactionAsync<TResult>(
            Func<CancellationToken, Task<TResult>> action,
            CancellationToken cancellationToken = default)
        {
            var result = await action(cancellationToken);
            await context.SaveChangesAsync(cancellationToken);
            return result;
        }
    }
}
