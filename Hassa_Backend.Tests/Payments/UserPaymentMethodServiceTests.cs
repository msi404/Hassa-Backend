using Hassa_Backend.Data;
using Hassa_Backend.Exceptions;
using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Repositories;
using Hassa_Backend.Services;
using Hassa_Backend.Services.Deliveries;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.DTOs.UserManagment;
using Hassa_Backend.Models.Cards;
using Hassa_Backend.Models.LikeCard;
using Hassa_Backend.Services.Fulfillment;
using Hassa_Backend.Services.LikeCard;
using Hassa_Backend.Services.Payments;
using Hassa_Backend.Services.BeinConnect;
using Hassa_Backend.Models.BeinConnect;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Models.Payments.QiCard;
using Hassa_Backend.Models.Payments.ZainCash;
using Hassa_Backend.Models.Catalog;
using Hassa_Backend.Services.Catalog;
using Hassa_Backend.Validators.Payments;
using Hassa_Backend.Validators.Store;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Text.Json;
using Mapster;
using Xunit;

namespace Hassa_Backend.Tests.Payments;

public sealed partial class UserPaymentMethodServiceTests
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

    [Theory]
    [InlineData(true, "SUCCESS", PaymentStatus.Paid, false)]
    [InlineData(true, "CREATED", PaymentStatus.Pending, false)]
    [InlineData(true, "FAILED", PaymentStatus.Failed, false)]
    [InlineData(true, "AUTHENTICATION_FAILED", PaymentStatus.Failed, false)]
    [InlineData(false, "SUCCESS", PaymentStatus.Paid, false)]
    [InlineData(false, "CREATED", PaymentStatus.Pending, true)]
    [InlineData(false, "FAILED", PaymentStatus.Failed, false)]
    public async Task QiCard_saved_method_charge_only_redirects_for_pending_authenticated_payments(
        bool withoutAuthenticate, string providerStatus, PaymentStatus expectedStatus, bool expectRedirect)
    {
        var handler = new CapturingHandler(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new
                {
                    paymentId = "provider-payment",
                    status = providerStatus,
                    canceled = false,
                    formUrl = "https://provider/form"
                }),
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
                AllowUnauthenticatedTokenCharges = withoutAuthenticate
            }),
            NullLogger<QiCardGateway>.Instance);

        var result = await gateway.ChargeTokenAsync(new ChargeTokenRequest
        {
            Amount = 1_000,
            Token = "saved-token"
        });

        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(expectRedirect ? "https://provider/form" : string.Empty, result.RedirectUrl);
        using var document = JsonDocument.Parse(handler.RequestBody!);
        Assert.Equal(withoutAuthenticate, document.RootElement.GetProperty("withoutAuthenticate").GetBoolean());
        Assert.False(document.RootElement.GetProperty("recurrent").GetBoolean());
        var paymentData = document.RootElement.GetProperty("paymentData");
        Assert.Equal("PAYMENT_TOKEN", paymentData.GetProperty("paymentType").GetString());
        Assert.Equal("saved-token", paymentData.GetProperty("paymentToken").GetString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task QiCard_save_card_flows_request_auth_tokens_by_default(bool tokenizeOnly)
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
                NotificationUrl = "https://backend/callback"
            }),
            NullLogger<QiCardGateway>.Instance);

        var result = tokenizeOnly
            ? await gateway.InitiateTokenizationAsync(new TokenizationRequest())
            : await gateway.InitiateAsync(new InitiatePaymentRequest
            {
                OrderId = Guid.NewGuid(),
                Amount = 1_000,
                SavePaymentMethod = true
            });

        Assert.Equal(PaymentStatus.Pending, result.Status);
        using var document = JsonDocument.Parse(handler.RequestBody!);
        Assert.True(document.RootElement.GetProperty("needPaymentToken").GetBoolean());
        Assert.Equal("AUTH", document.RootElement.GetProperty("tokenType").GetString());
        if (tokenizeOnly)
        {
            Assert.True(document.RootElement.GetProperty("nonPaymentOperation").GetBoolean());
            Assert.False(document.RootElement.TryGetProperty("amount", out _));
        }
        else
        {
            Assert.Equal(1_000, document.RootElement.GetProperty("amount").GetDecimal());
        }
    }

    [Fact]
    public async Task ZainCash_uses_the_unique_payment_attempt_as_its_external_reference()
    {
        var handler = new ZainCashInitiationHandler();
        var gateway = new ZainCashGateway(
            new HttpClient(handler),
            Options.Create(new ZainCashOptions
            {
                BaseUrl = "https://provider/",
                ClientId = "client",
                ClientSecret = "secret",
                CallbackSigningKey = "callback-signing-key-callback-signing-key",
                ServiceType = "Hassa Store",
                ReturnUrl = "https://frontend/result"
            }),
            NullLogger<ZainCashGateway>.Instance);
        var orderId = Guid.NewGuid();
        var paymentAttemptId = Guid.NewGuid();

        var result = await gateway.InitiateAsync(new InitiatePaymentRequest
        {
            PaymentAttemptId = paymentAttemptId,
            OrderId = orderId,
            OrderReference = "ORD-RETRY-TEST",
            Amount = 1_000
        });

        Assert.Equal(PaymentStatus.Pending, result.Status);
        using var document = JsonDocument.Parse(handler.InitiationRequestBody!);
        Assert.Equal(
            paymentAttemptId,
            document.RootElement.GetProperty("externalReferenceId").GetGuid());
        Assert.NotEqual(
            orderId,
            document.RootElement.GetProperty("externalReferenceId").GetGuid());
        Assert.Equal("ORD-RETRY-TEST", document.RootElement.GetProperty("orderId").GetString());
    }

    [Fact]
    public async Task Checkout_pay_and_save_returns_a_pending_id_then_verification_activates_it()
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        CurrentUser.Configure(new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, userId.ToString())],
                    "Test"))
            }
        });

        var order = new Order
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            OrderNumber = Order.GenerateNumber(),
            Currency = "IQD",
            CreatedAt = DateTime.UtcNow
        };
        order.AddOrIncrementItem(new Product
        {
            Id = Guid.NewGuid(),
            Title = "Test card",
            Currency = "IQD",
            Price = 10_000,
            BrandId = Guid.NewGuid(),
            PlatformId = Guid.NewGuid()
        }, 1);
        fixture.Context.Orders.Add(order);
        await fixture.Context.SaveChangesAsync();

        var gateway = new FakeTokenizingGateway();
        var service = new PaymentGatewayService(
            fixture.UnitOfWork,
            new PaymentGatewayFactory([gateway]),
            fixture.Service,
            new NoDeliveryDispatchService(),
            NullLogger<PaymentGatewayService>.Instance);

        var result = await service.InitiatePaymentAsync(
            order.Id,
            PaymentProvider.QiCard,
            savePaymentMethod: true);

        Assert.NotNull(result.TokenizationId);
        var method = await fixture.Context.UserPaymentMethods.SingleAsync();
        Assert.Equal(result.TokenizationId, method.Id);
        Assert.Equal(userId, method.UserId);
        Assert.Equal(PaymentProvider.QiCard, method.Provider);
        Assert.Equal("provider-payment-id", method.ProviderReference);
        Assert.Equal(UserPaymentMethodStatus.Pending, method.Status);
        var payment = await fixture.Context.Payments.SingleAsync();
        Assert.True(payment.SavePaymentMethodRequested);

        var verification = await service.VerifyPaymentAsync(payment.Id);

        Assert.Equal(PaymentStatus.Paid, verification.Status);
        var activated = await fixture.Context.UserPaymentMethods.SingleAsync();
        Assert.Equal(result.TokenizationId, activated.Id);
        Assert.Equal(UserPaymentMethodStatus.Active, activated.Status);
        Assert.Equal("8582", activated.LastFour);
        Assert.NotEqual("provider-secret-token", activated.Token);
    }

    [Fact]
    public async Task Adding_an_item_does_not_create_a_payment_and_clearing_soft_deletes_the_cart()
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        ConfigureCurrentUser(userId);
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Title = "Test card",
            Currency = "IQD",
            Price = 10_000,
            CardActualPrice = 8,
            CardCurrency = "USD",
            IsPublished = true,
            BrandId = Guid.NewGuid(),
            PlatformId = Guid.NewGuid()
        };
        fixture.Context.Products.Add(product);
        await fixture.Context.SaveChangesAsync();
        fixture.Context.ChangeTracker.Clear();
        var service = new CartService(fixture.UnitOfWork, new NoCartReservationService(), new NoDeliveryDispatchService());

        var cart = await service.AddItemAsync(new AddCartItemDTO
        {
            ProductId = product.Id,
            Quantity = 1
        });

        Assert.Null(cart.PaymentId);
        Assert.Empty(fixture.Context.Payments);
        var orderId = cart.Id;
        var cartItem = Assert.Single(cart.OrderItems);
        Assert.Equal(8, cartItem.ActualPrice);
        Assert.Equal("USD", cartItem.ActualCurrency);
        var itemId = cartItem.Id;

        var cleared = await service.ClearAsync();

        Assert.Null(cleared);
        Assert.Empty(fixture.Context.Orders);
        Assert.Empty(fixture.Context.OrderItems);
        Assert.True((await fixture.Context.Orders.IgnoreQueryFilters().SingleAsync(o => o.Id == orderId)).IsDeleted);
        Assert.True((await fixture.Context.OrderItems.IgnoreQueryFilters().SingleAsync(i => i.Id == itemId)).IsDeleted);
    }

    [Fact]
    public async Task Getting_the_cart_returns_compact_platform_hierarchy_and_actual_price()
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        ConfigureCurrentUser(userId);
        var platformType = new PlatformType
        {
            Id = Guid.NewGuid(),
            Name = "Digital Cards",
            NameEn = "Digital Cards EN",
            ImagePath = "/types/cards.png"
        };
        var platform = new Platform
        {
            Id = Guid.NewGuid(),
            Name = "Stores",
            NameEn = "Stores EN",
            ImagePath = "/platforms/stores.png",
            Color1 = "#112233",
            Color2 = "#445566",
            PlatformTypeId = platformType.Id
        };
        var platformLeaf = new Platform
        {
            Id = Guid.NewGuid(),
            Name = "Steam",
            NameEn = "Steam EN",
            ImagePath = "/platforms/steam.png",
            Color1 = "#778899",
            Color2 = "#AABBCC",
            PlatformParantId = platform.Id
        };
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Title = "Steam card",
            Currency = "IQD",
            Price = 15_000,
            Source = ProductSource.LikeCard,
            ApiProductId = 123,
            IsPublished = true,
            BrandId = Guid.NewGuid(),
            PlatformId = platformLeaf.Id
        };
        var order = new Order
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            OrderNumber = Order.GenerateNumber(),
            Currency = "IQD",
            Status = OrderStatus.Draft,
            PaymentStatus = PaymentStatus.Pending
        };
        order.AddOrIncrementItem(product, 1);
        fixture.Context.AddRange(platformType, platform, platformLeaf, product, order);
        await fixture.Context.SaveChangesAsync();
        fixture.Context.ChangeTracker.Clear();
        var service = new CartService(
            fixture.UnitOfWork,
            new NoCartReservationService(),
            new NoDeliveryDispatchService(),
            new FixedCatalogProvider(123, 10));

        var cart = await service.GetCartAsync();

        Assert.NotNull(cart);
        var item = Assert.Single(cart.OrderItems);
        Assert.Equal(10, item.ActualPrice);
        Assert.Equal("USD", item.ActualCurrency);
        Assert.NotNull(item.PlatformType);
        Assert.Equal("Digital Cards", item.PlatformType.Title);
        Assert.Equal("/types/cards.png", item.PlatformType.ImagePath);
        Assert.NotNull(item.Platform);
        Assert.Equal("Stores", item.Platform.Title);
        Assert.Equal("/platforms/stores.png", item.Platform.ImagePath);
        Assert.Equal("#112233", item.Platform.Color1);
        Assert.Equal("#445566", item.Platform.Color2);
        Assert.NotNull(item.PlatformLeaf);
        Assert.Equal("Steam", item.PlatformLeaf.Title);
        Assert.Equal("/platforms/steam.png", item.PlatformLeaf.ImagePath);
        Assert.Equal("#778899", item.PlatformLeaf.Color1);
        Assert.Equal("#AABBCC", item.PlatformLeaf.Color2);
    }

    [Fact]
    public async Task Removing_the_last_item_soft_deletes_the_empty_cart_order()
    {
        await using var fixture = CreateFixture();
        ConfigureCurrentUser(Guid.NewGuid());
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Title = "Last cart item",
            Currency = "IQD",
            Price = 1,
            IsPublished = true,
            Source = ProductSource.LikeCard,
            ProductType = ProductType.Card,
            BrandId = Guid.NewGuid(),
            PlatformId = Guid.NewGuid()
        };
        fixture.Context.Products.Add(product);
        await fixture.Context.SaveChangesAsync();
        var service = new CartService(fixture.UnitOfWork, new NoCartReservationService(), new NoDeliveryDispatchService());
        var cart = await service.AddItemAsync(new AddCartItemDTO
        {
            ProductId = product.Id,
            Quantity = 1
        });
        var itemId = Assert.Single(cart.OrderItems).Id!.Value;

        var result = await service.RemoveItemAsync(itemId);

        Assert.Null(result);
        Assert.Empty(fixture.Context.Orders);
        Assert.Empty(fixture.Context.OrderItems);
        Assert.True((await fixture.Context.Orders.IgnoreQueryFilters().SingleAsync()).IsDeleted);
        Assert.True((await fixture.Context.OrderItems.IgnoreQueryFilters().SingleAsync()).IsDeleted);
    }

    [Fact]
    public async Task Updating_an_item_in_an_empty_cart_returns_a_controlled_not_found_error()
    {
        await using var fixture = CreateFixture();
        ConfigureCurrentUser(Guid.NewGuid());
        var service = new CartService(fixture.UnitOfWork, new NoCartReservationService(), new NoDeliveryDispatchService());

        var exception = await Assert.ThrowsAsync<CartException>(
            () => service.UpdateItemAsync(Guid.NewGuid(), 1));

        Assert.Equal(StatusCodes.Status404NotFound, exception.StatusCode);
        Assert.Equal("The cart is empty.", exception.Message);
    }

    [Fact]
    public async Task Failed_payment_registration_does_not_attach_a_payment_id_to_the_draft_cart()
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        ConfigureCurrentUser(userId);
        var order = new Order
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            OrderNumber = Order.GenerateNumber(),
            Currency = "IQD",
            CreatedAt = DateTime.UtcNow
        };
        order.AddOrIncrementItem(new Product
        {
            Id = Guid.NewGuid(),
            Title = "Test card",
            Currency = "IQD",
            Price = 10_000,
            BrandId = Guid.NewGuid(),
            PlatformId = Guid.NewGuid()
        }, 1);
        fixture.Context.Orders.Add(order);
        await fixture.Context.SaveChangesAsync();
        var service = new PaymentGatewayService(
            fixture.UnitOfWork,
            new PaymentGatewayFactory([new FakeTokenizingGateway(PaymentStatus.Failed)]),
            fixture.Service,
            new NoDeliveryDispatchService(),
            NullLogger<PaymentGatewayService>.Instance);

        var result = await service.InitiatePaymentAsync(order.Id, PaymentProvider.QiCard);

        Assert.Equal(PaymentStatus.Failed, result.Status);
        var draft = await fixture.Context.Orders.SingleAsync();
        Assert.Equal(OrderStatus.Draft, draft.Status);
        Assert.Null(draft.PaymentId);
        Assert.Equal(PaymentStatus.Pending, draft.PaymentStatus);
        Assert.Equal(PaymentStatus.Failed, (await fixture.Context.Payments.SingleAsync()).PaymentStatus);
    }

    [Theory]
    [InlineData(PaymentProvider.QiCard)]
    [InlineData(PaymentProvider.ZainCash)]
    public async Task Payment_gateway_receives_the_order_total_including_delivery_fee(
        PaymentProvider provider)
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        ConfigureCurrentUser(userId);
        var order = new Order
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            OrderNumber = Order.GenerateNumber(),
            Currency = "IQD",
            Status = OrderStatus.Pending,
            PaymentStatus = PaymentStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };
        order.AddOrIncrementItem(new Product
        {
            Id = Guid.NewGuid(),
            Title = "Device",
            Currency = "IQD",
            Price = 60_000,
            Source = ProductSource.Nojoom,
            ProductType = ProductType.Device,
            BrandId = Guid.NewGuid(),
            PlatformId = Guid.NewGuid()
        }, 1);
        order.SetDeliveryFee(3_000);
        fixture.Context.Orders.Add(order);
        await fixture.Context.SaveChangesAsync();

        var gateway = new CapturingAmountGateway(provider);
        var service = new PaymentGatewayService(
            fixture.UnitOfWork,
            new PaymentGatewayFactory([gateway]),
            fixture.Service,
            new NoDeliveryDispatchService(),
            NullLogger<PaymentGatewayService>.Instance);

        await service.InitiatePaymentAsync(order.Id, provider);

        Assert.Equal(63_000, gateway.Amount);
        Assert.Equal(63_000, (await fixture.Context.Payments.SingleAsync()).Amount);
        Assert.Equal(63_000, (await fixture.Context.PaymentTransactions.SingleAsync()).Amount);
    }

    [Fact]
    public async Task ZainCash_retries_for_the_same_order_use_distinct_payment_attempt_references()
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        ConfigureCurrentUser(userId);
        var order = new Order
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            OrderNumber = Order.GenerateNumber(),
            Currency = "IQD",
            Status = OrderStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };
        order.AddOrIncrementItem(new Product
        {
            Id = Guid.NewGuid(),
            Title = "Retry card",
            Currency = "IQD",
            Price = 1_000,
            BrandId = Guid.NewGuid(),
            PlatformId = Guid.NewGuid()
        }, 1);
        fixture.Context.Orders.Add(order);
        await fixture.Context.SaveChangesAsync();
        var gateway = new FailingZainCashGateway();
        var service = new PaymentGatewayService(
            fixture.UnitOfWork,
            new PaymentGatewayFactory([gateway]),
            fixture.Service,
            new NoDeliveryDispatchService(),
            NullLogger<PaymentGatewayService>.Instance);

        await service.InitiatePaymentAsync(order.Id, PaymentProvider.ZainCash);
        Assert.Equal(OrderStatus.Draft, order.Status);
        // Checkout validates and freezes the restored draft again before each new attempt.
        order.Status = OrderStatus.Pending;
        await fixture.Context.SaveChangesAsync();
        await service.InitiatePaymentAsync(order.Id, PaymentProvider.ZainCash);

        Assert.Equal(2, gateway.PaymentAttemptIds.Count);
        Assert.DoesNotContain(Guid.Empty, gateway.PaymentAttemptIds);
        Assert.Equal(2, gateway.PaymentAttemptIds.Distinct().Count());
        var persistedPaymentIds = await fixture.Context.Payments
            .Select(payment => payment.Id)
            .ToListAsync();
        Assert.Equal(
            gateway.PaymentAttemptIds.Order(),
            persistedPaymentIds.Order());
    }

    [Fact]
    public async Task Fulfillment_confirm_resolves_the_external_reference_and_verifies_the_local_payment()
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        ConfigureCurrentUser(userId);
        var order = new Order
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            OrderNumber = Order.GenerateNumber(),
            Currency = "IQD",
            Status = OrderStatus.Confirmed,
            PaymentStatus = PaymentStatus.Paid,
            CreatedAt = DateTime.UtcNow
        };
        order.AddOrIncrementItem(new Product
        {
            Id = Guid.NewGuid(),
            Title = "Non-card product",
            Currency = "IQD",
            Price = 1,
            Source = ProductSource.LikeCard,
            ProductType = ProductType.Device,
            BrandId = Guid.NewGuid(),
            PlatformId = Guid.NewGuid()
        }, 1);
        var providerReference = Guid.NewGuid();
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            Provider = PaymentProvider.QiCard,
            ProviderReference = providerReference.ToString(),
            PaymentId = providerReference.ToString(),
            PaymentStatus = PaymentStatus.Paid,
            Amount = 1,
            Currency = "IQD",
            Gateway = "QiCard"
        };
        fixture.Context.Orders.Add(order);
        fixture.Context.Payments.Add(payment);
        order.PaymentId = payment.Id;
        await fixture.Context.SaveChangesAsync();
        fixture.Context.ChangeTracker.Clear();
        var service = new FulfillmentService(
            fixture.UnitOfWork,
            new PaidPaymentGatewayService(payment.Id),
            new UnusedLikeCardService(),
            new UnusedCardsService(),
            new NoCartReservationService(),
            new NoDeliveryDispatchService(),
            new EphemeralDataProtectionProvider(),
            NullLogger<FulfillmentService>.Instance);

        var result = await service.ConfirmAndFulfillAsync(providerReference);

        Assert.True(result.Fulfilled);
        Assert.Equal(PaymentStatus.Paid, result.PaymentStatus);
    }

    [Fact]
    public async Task Fulfillment_creates_one_pending_bein_record_when_confirmation_is_retried()
    {
        await using var fixture = CreateFixture();
        var user = new User
        {
            Id = Guid.NewGuid(),
            UserName = "bein-customer",
            FullName = "BeIN Customer"
        };
        ConfigureCurrentUser(user.Id);
        var product = new Product
        {
            Id = Guid.NewGuid(),
            ApiProductId = 9001,
            Title = "BeIN Connect",
            Currency = "IQD",
            Price = 25_000,
            Source = ProductSource.Nojoom,
            ProductType = ProductType.CardPremium,
            IsSubscription = true,
            PremiumPlanId = "bein-plan-1",
            BrandId = Guid.NewGuid(),
            PlatformId = Guid.NewGuid()
        };
        var order = new Order
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            User = user,
            OrderNumber = Order.GenerateNumber(),
            Currency = "IQD",
            Status = OrderStatus.Pending,
            PaymentStatus = PaymentStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };
        var item = order.AddOrIncrementItem(product, 1);
        item.AddProviderReservations(["bein-hold-1"]);
        var providerReference = Guid.NewGuid();
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            Provider = PaymentProvider.QiCard,
            ProviderReference = providerReference.ToString(),
            PaymentId = providerReference.ToString(),
            PaymentStatus = PaymentStatus.Pending,
            Amount = order.TotalAmount,
            Currency = "IQD",
            Gateway = "QiCard"
        };
        order.PaymentId = payment.Id;
        fixture.Context.Users.Add(user);
        fixture.Context.Products.Add(product);
        fixture.Context.Orders.Add(order);
        fixture.Context.Payments.Add(payment);
        await fixture.Context.SaveChangesAsync();
        fixture.Context.ChangeTracker.Clear();
        var service = new FulfillmentService(
            fixture.UnitOfWork,
            new PaidPaymentGatewayService(payment.Id),
            new UnusedLikeCardService(),
            new SuccessfulCardsService(),
            new NoCartReservationService(),
            new NoDeliveryDispatchService(),
            new EphemeralDataProtectionProvider(),
            NullLogger<FulfillmentService>.Instance);

        var first = await service.ConfirmAndFulfillAsync(providerReference);
        var second = await service.ConfirmAndFulfillAsync(providerReference);

        Assert.True(first.Fulfilled);
        Assert.True(second.Fulfilled);
        var subscription = await fixture.Context.BeinConnectSubscriptions.SingleAsync();
        Assert.Equal(item.Id, subscription.OrderItemId);
        Assert.Equal(user.Id, subscription.UserId);
        Assert.False(subscription.IsClaimed);
        Assert.Single(second.Order.OrderItems);
        Assert.NotNull(second.Order.OrderItems.Single().BeinConnectSubscription);
    }

    [Fact]
    public async Task Product_patch_updates_subscription_flag_and_filter_uses_it()
    {
        await using var fixture = CreateFixture();
        var subscription = new Product
        {
            Id = Guid.NewGuid(),
            Title = "Subscription",
            Currency = "IQD",
            BrandId = Guid.NewGuid(),
            PlatformId = Guid.NewGuid()
        };
        var standard = new Product
        {
            Id = Guid.NewGuid(),
            Title = "Standard",
            Currency = "IQD",
            BrandId = Guid.NewGuid(),
            PlatformId = Guid.NewGuid()
        };
        fixture.Context.Products.AddRange(subscription, standard);
        await fixture.Context.SaveChangesAsync();
        var service = new ProductService(
            fixture.UnitOfWork,
            new ProductCreateDTOValidator(),
            new ProductUpdateDTOValidator(),
            null!,
            NullLogger<ProductService>.Instance);

        var patched = await service.Patch(subscription.Id, new ProductPatchDTO
        {
            IsSubscription = true
        });
        var filtered = await service.GetAll(new ProductFilterDTO
        {
            IsSubscription = true,
            PageSize = 10
        });

        Assert.NotNull(patched);
        Assert.True(patched.IsSubscription);
        Assert.Equal(1, filtered.TotalCount);
        Assert.True(await fixture.Context.Products
            .Where(product => product.Id == subscription.Id)
            .Select(product => product.IsSubscription)
            .SingleAsync());
        Assert.False(standard.IsSubscription);
    }

    [Fact]
    public async Task Bein_put_claims_the_record_and_exposes_it_in_the_order_item_audit()
    {
        await using var fixture = CreateFixture();
        var user = new User
        {
            Id = Guid.NewGuid(),
            UserName = "bein-owner",
            PhoneNumber = "9647701234567",
            FullName = "Account Owner"
        };
        ConfigureCurrentUser(user.Id);
        var product = new Product
        {
            Id = Guid.NewGuid(),
            ApiProductId = 9002,
            Title = "BeIN Connect",
            Currency = "IQD",
            Price = 25_000,
            Source = ProductSource.Nojoom,
            ProductType = ProductType.CardPremium,
            IsSubscription = true,
            PremiumPlanId = "bein-plan-2",
            BrandId = Guid.NewGuid(),
            PlatformId = Guid.NewGuid()
        };
        var order = new Order
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            User = user,
            OrderNumber = Order.GenerateNumber(),
            Currency = "IQD",
            Status = OrderStatus.Delivered,
            PaymentStatus = PaymentStatus.Paid,
            CreatedAt = DateTime.UtcNow
        };
        var item = order.AddOrIncrementItem(product, 1);
        var record = new BeinConnectSubscription
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            User = user,
            OrderItemId = item.Id,
            OrderItem = item,
            CreatedAt = DateTime.UtcNow
        };
        item.BeinConnectSubscription = record;
        var issuance = new CardIssuance
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            OrderItemId = item.Id,
            OrderItem = item,
            ProductId = product.Id,
            ApiProductId = product.ApiProductId,
            Source = ProductSource.Nojoom,
            Status = CardIssuanceStatus.Issued,
            CreatedAt = DateTime.UtcNow
        };
        fixture.Context.Users.Add(user);
        fixture.Context.Products.Add(product);
        fixture.Context.Orders.Add(order);
        fixture.Context.BeinConnectSubscriptions.Add(record);
        fixture.Context.Set<CardIssuance>().Add(issuance);
        await fixture.Context.SaveChangesAsync();
        fixture.Context.ChangeTracker.Clear();
        var provider = new SuccessfulBeinConnectClient();
        var service = new BeinConnectService(
            provider,
            fixture.UnitOfWork,
            null!, // Same account phone does not use OTP.
            new BeinPhoneVerificationService(new EphemeralDataProtectionProvider(), TimeProvider.System),
            NullLogger<BeinConnectService>.Instance);

        var result = await service.UpdateSubscriptionAsync(item.Id, new BeinSubscriptionUpdateRequest
        {
            FirstName = "Ahmed",
            LastName = "Ali",
            Phone = "0770 123 4567",
            ProvinceId = 7
        });

        Assert.True(result.IsClaimed);
        Assert.Equal("Account Owner", result.ClientName);
        Assert.Equal("9647701234567", result.PhoneNumber);
        Assert.Equal("bein-plan-2", provider.PlanId);
        Assert.Equal("Account Owner", provider.ClientName);
        Assert.Equal("+9647701234567", provider.Phone);

        fixture.Context.ChangeTracker.Clear();
        // Keep this test's custom mapping independent of projections cached by other test classes.
        var auditMapping = new TypeAdapterConfig();
        auditMapping.NewConfig<BeinConnectSubscription, BeinConnectSubscriptionDTO>()
            .Map(destination => destination.ClientName, source => source.User.FullName);
        var audited = await fixture.Context.Orders
            .ProjectToType<OrderDTO>(auditMapping)
            .SingleAsync(candidate => candidate.Id == order.Id);
        var auditedSubscription = Assert.Single(audited.OrderItems).BeinConnectSubscription;
        Assert.NotNull(auditedSubscription);
        Assert.True(auditedSubscription.IsClaimed);
        Assert.Equal("Ahmed", auditedSubscription.FirstName);
        Assert.Equal("Ali", auditedSubscription.LastName);
        Assert.Equal("Account Owner", auditedSubscription.ClientName);
        Assert.Equal(7, auditedSubscription.ProvinceId);
        Assert.Equal("9647701234567", auditedSubscription.PhoneNumber);
    }

    [Fact]
    public async Task ZainCash_confirm_returns_delivery_details_when_callback_dispatched_before_confirm()
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        ConfigureCurrentUser(userId);
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Title = "Delivered device",
            Currency = "IQD",
            Price = 250_000,
            Source = ProductSource.LikeCard,
            ProductType = ProductType.Device,
            BrandId = Guid.NewGuid(),
            PlatformId = Guid.NewGuid()
        };
        var delivery = new Delivery
        {
            Id = Guid.NewGuid(),
            Status = DeliveryStatus.Pending,
            Provider = "Boxy",
            ExternalReference = "boxy-order-123",
            DispatchedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        };
        var order = new Order
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            OrderNumber = Order.GenerateNumber(),
            Currency = "IQD",
            Status = OrderStatus.Processing,
            PaymentStatus = PaymentStatus.Paid,
            RecipientName = "Zain Cash Customer",
            PhoneNumber = "9647800000000",
            DeliveryId = delivery.Id,
            CreatedAt = DateTime.UtcNow
        };
        order.AddOrIncrementItem(product, 1);
        var providerReference = Guid.NewGuid();
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            Provider = PaymentProvider.ZainCash,
            ProviderReference = providerReference.ToString(),
            PaymentId = providerReference.ToString(),
            PaymentStatus = PaymentStatus.Paid,
            Amount = order.TotalAmount,
            Currency = "IQD",
            Gateway = "ZainCash"
        };
        order.PaymentId = payment.Id;
        fixture.Context.Products.Add(product);
        fixture.Context.Deliveries.Add(delivery);
        fixture.Context.Orders.Add(order);
        fixture.Context.Payments.Add(payment);
        await fixture.Context.SaveChangesAsync();
        fixture.Context.ChangeTracker.Clear();
        var service = new FulfillmentService(
            fixture.UnitOfWork,
            new PaidPaymentGatewayService(payment.Id),
            new UnusedLikeCardService(),
            new UnusedCardsService(),
            new NoCartReservationService(),
            new ExistingDeliveryDispatchService(),
            new EphemeralDataProtectionProvider(),
            NullLogger<FulfillmentService>.Instance);

        var result = await service.ConfirmAndFulfillAsync(providerReference);

        Assert.True(result.Fulfilled);
        Assert.Equal(order.Id, result.Order.Id);
        Assert.Equal(order.RecipientName, result.Order.RecipientName);
        Assert.Equal(order.PhoneNumber, result.Order.PhoneNumber);
        Assert.Equal(delivery.Id, result.Order.DeliveryId);
        Assert.NotNull(result.Order.Delivery);
        Assert.Equal(delivery.Id, result.Order.Delivery.Id);
        Assert.Equal(delivery.Provider, result.Order.Delivery.Provider);
        Assert.Equal(delivery.ExternalReference, result.Order.Delivery.ExternalReference);
        Assert.Single(result.Order.OrderItems);
        Assert.Equal(product.Title, result.Order.OrderItems.Single().Name);
    }

    [Fact]
    public async Task Fulfillment_confirm_issues_each_dynamic_slot_once_on_repeated_confirmation()
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        ConfigureCurrentUser(userId);
        var platformType = new PlatformType
        {
            Id = Guid.NewGuid(),
            Name = "البطاقات الرقمية",
            NameEn = "Digital Cards"
        };
        var rootPlatform = new Platform
        {
            Id = Guid.NewGuid(),
            Name = "المتاجر",
            NameEn = "Stores",
            PlatformTypeId = platformType.Id
        };
        var productPlatform = new Platform
        {
            Id = Guid.NewGuid(),
            Name = "متجر تجريبي",
            NameEn = "Demo Store",
            PlatformParantId = rootPlatform.Id
        };
        var product = new Product
        {
            Id = Guid.NewGuid(),
            ApiProductId = 376,
            Title = "Two-unit card",
            Currency = "IQD",
            Price = 1,
            Source = ProductSource.LikeCard,
            ProductType = ProductType.Card,
            BrandId = Guid.NewGuid(),
            PlatformId = productPlatform.Id,
        };
        var order = new Order
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            OrderNumber = Order.GenerateNumber(),
            Currency = "IQD",
            Status = OrderStatus.Pending,
            PaymentStatus = PaymentStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };
        order.AddOrIncrementItem(product, 2);
        var providerReference = Guid.NewGuid();
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            Provider = PaymentProvider.QiCard,
            ProviderReference = providerReference.ToString(),
            PaymentId = providerReference.ToString(),
            PaymentStatus = PaymentStatus.Pending,
            Amount = 2,
            Currency = "IQD",
            Gateway = "QiCard"
        };
        order.PaymentId = payment.Id;
        fixture.Context.AddRange(platformType, rootPlatform, productPlatform);
        fixture.Context.Products.Add(product);
        fixture.Context.Orders.Add(order);
        fixture.Context.Payments.Add(payment);
        await fixture.Context.SaveChangesAsync();
        fixture.Context.ChangeTracker.Clear();
        var likeCard = new SuccessfulLikeCardService(product.ApiProductId);
        var service = new FulfillmentService(
            fixture.UnitOfWork,
            new PaidPaymentGatewayService(payment.Id),
            likeCard,
            new UnusedCardsService(),
            new NoCartReservationService(),
            new NoDeliveryDispatchService(),
            new EphemeralDataProtectionProvider(),
            NullLogger<FulfillmentService>.Instance);

        var first = await service.ConfirmAndFulfillAsync(providerReference);
        var second = await service.ConfirmAndFulfillAsync(providerReference);

        Assert.True(first.Fulfilled);
        Assert.True(second.Fulfilled);
        Assert.Equal(2, first.Cards.Count);
        Assert.Equal(2, second.Cards.Count);
        Assert.All(first.Cards, card =>
        {
            Assert.Null(card.AccountType);
            Assert.Equal("Digital Cards", card.ProductType);
        });
        Assert.All(second.Cards, card =>
        {
            Assert.Null(card.AccountType);
            Assert.Equal("Digital Cards", card.ProductType);
        });
        Assert.Equal(1, likeCard.CreateBulkOrderCalls);
        var issuances = await fixture.Context.Set<CardIssuance>().OrderBy(row => row.UnitIndex).ToListAsync();
        Assert.Equal(2, issuances.Count);
        Assert.Equal([0, 1], issuances.Select(row => row.UnitIndex));
        Assert.Equal(
            issuances.Select(row => row.Id).Order(),
            first.Cards.Select(card => card.CardId).Order());
        Assert.Equal(
            issuances.Select(row => row.Id).Order(),
            second.Cards.Select(card => card.CardId).Order());
    }

    [Fact]
    public async Task Fulfillment_confirm_reports_likecard_wallet_shortage_as_retryable()
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        ConfigureCurrentUser(userId);
        var product = new Product
        {
            Id = Guid.NewGuid(),
            ApiProductId = 376,
            Title = "Card",
            Currency = "IQD",
            Price = 1,
            Source = ProductSource.LikeCard,
            ProductType = ProductType.Card,
            BrandId = Guid.NewGuid(),
            PlatformId = Guid.NewGuid()
        };
        var order = new Order
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            OrderNumber = Order.GenerateNumber(),
            Currency = "IQD",
            Status = OrderStatus.Pending,
            PaymentStatus = PaymentStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };
        order.AddOrIncrementItem(product, 1);
        var providerReference = Guid.NewGuid();
        var payment = new Payment
        {
            Id = Guid.NewGuid(),
            OrderId = order.Id,
            Provider = PaymentProvider.QiCard,
            ProviderReference = providerReference.ToString(),
            PaymentId = providerReference.ToString(),
            PaymentStatus = PaymentStatus.Pending,
            Amount = 1,
            Currency = "IQD",
            Gateway = "QiCard"
        };
        order.PaymentId = payment.Id;
        fixture.Context.Products.Add(product);
        fixture.Context.Orders.Add(order);
        fixture.Context.Payments.Add(payment);
        await fixture.Context.SaveChangesAsync();
        fixture.Context.ChangeTracker.Clear();
        var service = new FulfillmentService(
            fixture.UnitOfWork,
            new PaidPaymentGatewayService(payment.Id),
            new InsufficientBalanceLikeCardService(),
            new UnusedCardsService(),
            new NoCartReservationService(),
            new NoDeliveryDispatchService(),
            new EphemeralDataProtectionProvider(),
            NullLogger<FulfillmentService>.Instance);

        var result = await service.ConfirmAndFulfillAsync(providerReference);

        Assert.False(result.Fulfilled);
        Assert.Equal(PaymentStatus.Paid, result.PaymentStatus);
        Assert.Equal(FulfillmentResponse.LikeCardInsufficientBalanceErrorCode, result.ErrorCode);
        Assert.True(result.CanRetry);
        Assert.Contains("Top up", result.Error);
        Assert.Empty(result.Cards);
        Assert.Empty(fixture.Context.Set<CardIssuance>());
    }

    [Fact]
    public async Task Order_history_returns_exactly_the_dynamic_quantity_of_issuance_slots()
    {
        await using var fixture = CreateFixture();
        var userId = Guid.NewGuid();
        ConfigureCurrentUser(userId);
        var order = new Order
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            OrderNumber = Order.GenerateNumber(),
            Currency = "IQD",
            Status = OrderStatus.Delivered,
            PaymentStatus = PaymentStatus.Paid,
            CreatedAt = DateTime.UtcNow
        };
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Title = "Dynamic quantity card",
            Currency = "IQD",
            Price = 1,
            Source = ProductSource.LikeCard,
            ProductType = ProductType.Card,
            BrandId = Guid.NewGuid(),
            PlatformId = Guid.NewGuid()
        };
        var item = order.AddOrIncrementItem(product, 2);
        var expectedCardIds = new[] { Guid.NewGuid(), Guid.NewGuid() };

        fixture.Context.Products.Add(product);
        fixture.Context.Orders.Add(order);
        fixture.Context.Set<CardIssuance>().AddRange(
            CreateIssuance(expectedCardIds[0], order, item, product, unitIndex: 0),
            CreateIssuance(expectedCardIds[1], order, item, product, unitIndex: 1),
            CreateIssuance(Guid.NewGuid(), order, item, product, unitIndex: 2));
        await fixture.Context.SaveChangesAsync();
        fixture.Context.ChangeTracker.Clear();

        var service = new FulfillmentService(
            fixture.UnitOfWork,
            new PaidPaymentGatewayService(Guid.Empty),
            new UnusedLikeCardService(),
            new UnusedCardsService(),
            new NoCartReservationService(),
            new NoDeliveryDispatchService(),
            new EphemeralDataProtectionProvider(),
            NullLogger<FulfillmentService>.Instance);

        var cards = await service.GetCardsForOrderAsync(order.Id);
        var revealed = await service.RevealCardAsync(order.Id, expectedCardIds[0]);

        Assert.Equal(2, cards.Count);
        Assert.Equal(expectedCardIds.Order(), cards.Select(card => card.CardId).Order());
        Assert.Equal(expectedCardIds[0], revealed.CardId);
    }

    private static CardIssuance CreateIssuance(
        Guid id,
        Order order,
        OrderItem item,
        Product product,
        int unitIndex) => new()
        {
            Id = id,
            OrderId = order.Id,
            OrderItemId = item.Id,
            OrderItem = item,
            ProductId = product.Id,
            ApiProductId = product.ApiProductId,
            Source = product.Source,
            UnitIndex = unitIndex,
            BulkOrderId = $"bulk-{unitIndex}",
            ReferenceId = order.OrderNumber,
            Status = CardIssuanceStatus.Issued,
            CreatedAt = DateTime.UtcNow.AddSeconds(unitIndex)
        };

    [Fact]
    public void Tokenization_request_requires_an_absolute_http_return_url()
    {
        var validator = new TokenizeRequestDtoValidator(
            Options.Create(new QiCardOptions { FinishPaymentUrl = "https://store-uat.hassa.io/purchase/success" }));

        Assert.False(validator.Validate(new TokenizeRequestDto
        {
            Provider = PaymentProvider.QiCard,
            ReturnUrl = "not-a-url"
        }).IsValid);

        // Loopback (local frontend dev servers) is always allowed regardless of port.
        Assert.True(validator.Validate(new TokenizeRequestDto
        {
            Provider = PaymentProvider.QiCard,
            ReturnUrl = "http://localhost:5173/payment-methods/result"
        }).IsValid);

        // The app's own configured frontend host is allowed.
        Assert.True(validator.Validate(new TokenizeRequestDto
        {
            Provider = PaymentProvider.QiCard,
            ReturnUrl = "https://store-uat.hassa.io/payment-methods/result"
        }).IsValid);
    }

    [Fact]
    public void Tokenization_request_rejects_a_return_url_pointing_at_an_external_host()
    {
        var validator = new TokenizeRequestDtoValidator(
            Options.Create(new QiCardOptions { FinishPaymentUrl = "https://store-uat.hassa.io/purchase/success" }));

        // An attacker-controlled external host must never be accepted as a tokenization return
        // URL - it would become QiCard's post-flow redirect target (M-19, open redirect).
        Assert.False(validator.Validate(new TokenizeRequestDto
        {
            Provider = PaymentProvider.QiCard,
            ReturnUrl = "https://attacker.example.com/phishing"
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

    private static void ConfigureCurrentUser(Guid userId) =>
        CurrentUser.Configure(new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, userId.ToString())],
                    "Test"))
            }
        });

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

    private sealed class ZainCashInitiationHandler : HttpMessageHandler
    {
        public string? InitiationRequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.RequestUri?.AbsolutePath.EndsWith("/oauth2/token", StringComparison.Ordinal) == true)
            {
                return JsonResponse(
                    """{"access_token":"access-token","expires_in":300}""");
            }

            InitiationRequestBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);

            return JsonResponse(
                """{"status":"PENDING","transactionDetails":{"transactionId":"5e974b40-44ef-4a5d-a90e-61209642b862"},"redirectUrl":"https://provider/pay"}""");
        }

        private static HttpResponseMessage JsonResponse(string json) => new(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
        };
    }

    private sealed class FakeTokenizingGateway(PaymentStatus initiationStatus = PaymentStatus.Pending)
        : IPaymentGateway, ITokenizingPaymentGateway
    {
        public PaymentProvider Provider => PaymentProvider.QiCard;

        public Task<InitiatePaymentResult> InitiateAsync(
            InitiatePaymentRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new InitiatePaymentResult
            {
                ProviderReference = "provider-payment-id",
                RedirectUrl = "https://provider/form",
                Status = initiationStatus,
                Error = initiationStatus == PaymentStatus.Failed ? "Provider rejected registration." : null
            });

        public Task<PaymentVerificationResult> VerifyAsync(
            string providerReference,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new PaymentVerificationResult
            {
                ProviderReference = providerReference,
                Status = PaymentStatus.Paid,
                Token = "provider-secret-token",
                CardLastFour = "8582",
                CardBrand = "MASTER_CARD"
            });

        public Task<PaymentVerificationResult> HandleCallbackAsync(
            PaymentCallbackData data,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<InitiatePaymentResult> InitiateTokenizationAsync(
            TokenizationRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<InitiatePaymentResult> ChargeTokenAsync(
            ChargeTokenRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class NoDeliveryDispatchService : IDeliveryDispatchService
    {
        public bool RequiresDispatch(Order order) => false;

        public decimal GetDeliveryFee(Order order) => 0m;

        public Task<Delivery> DispatchAsync(
            Order order,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class FailingZainCashGateway : IPaymentGateway
    {
        public PaymentProvider Provider => PaymentProvider.ZainCash;
        public List<Guid> PaymentAttemptIds { get; } = [];

        public Task<InitiatePaymentResult> InitiateAsync(
            InitiatePaymentRequest request,
            CancellationToken cancellationToken = default)
        {
            PaymentAttemptIds.Add(request.PaymentAttemptId);
            return Task.FromResult(new InitiatePaymentResult
            {
                Status = PaymentStatus.Failed,
                Error = "Provider rejected this attempt."
            });
        }

        public Task<PaymentVerificationResult> VerifyAsync(
            string providerReference,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<PaymentVerificationResult> HandleCallbackAsync(
            PaymentCallbackData data,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class CapturingAmountGateway(PaymentProvider provider) : IPaymentGateway
    {
        public PaymentProvider Provider => provider;
        public decimal? Amount { get; private set; }

        public Task<InitiatePaymentResult> InitiateAsync(
            InitiatePaymentRequest request,
            CancellationToken cancellationToken = default)
        {
            Amount = request.Amount;
            return Task.FromResult(new InitiatePaymentResult
            {
                ProviderReference = Guid.NewGuid().ToString(),
                RedirectUrl = "https://provider/pay",
                Status = PaymentStatus.Pending
            });
        }

        public Task<PaymentVerificationResult> VerifyAsync(
            string providerReference,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<PaymentVerificationResult> HandleCallbackAsync(
            PaymentCallbackData data,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class ExistingDeliveryDispatchService : IDeliveryDispatchService
    {
        public bool RequiresDispatch(Order order) => true;

        public decimal GetDeliveryFee(Order order) => 3_000m;

        public Task<Delivery> DispatchAsync(
            Order order,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("An existing delivery must not be dispatched again.");
    }

    private sealed class NoCartReservationService : ICartReservationService
    {
        public bool RequiresProviderReservation(Product product) => false;

        public Task<IReadOnlyList<string>> ReserveAsync(
            Product product,
            int quantity,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>([]);
    }

    private sealed class FixedCatalogProvider(int productId, decimal price)
        : ICatalogProviderFactory, ICatalogProviderClient
    {
        public ProductSource Source => ProductSource.LikeCard;

        public ICatalogProviderClient Resolve(ProductSource source)
        {
            Assert.Equal(ProductSource.LikeCard, source);
            return this;
        }

        public Task<ExternalProductSnapshot> GetProductAsync(
            int externalProductId,
            CancellationToken cancellationToken = default)
        {
            Assert.Equal(productId, externalProductId);
            return Task.FromResult(new ExternalProductSnapshot
            {
                Found = true,
                ReferencePrice = price
            });
        }

        public Task<List<CatalogProductListItemDTO>> ListProductsAsync(
            int? categoryId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class PaidPaymentGatewayService(Guid expectedPaymentId) : IPaymentGatewayService
    {
        public Task<PaymentVerificationResult> VerifyPaymentAsync(
            Guid paymentId,
            CancellationToken cancellationToken = default)
        {
            Assert.Equal(expectedPaymentId, paymentId);
            return Task.FromResult(new PaymentVerificationResult
            {
                Status = PaymentStatus.Paid,
                ProviderReference = "different-provider-reference"
            });
        }

        public Task<PaymentInitiationResponse> InitiatePaymentAsync(Guid orderId, PaymentProvider provider, bool appChannel = false, Guid? paymentMethodId = null, bool savePaymentMethod = false, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<TokenizationInitiationResponse> InitiateTokenizationAsync(Guid userId, PaymentProvider provider, string returnUrl, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<UserPaymentMethodStatusDTO> VerifyPaymentMethodAsync(Guid userId, Guid paymentMethodId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<PaymentVerificationResult> HandleCallbackAsync(PaymentProvider provider, PaymentCallbackData data, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<int> ReconcilePendingPaymentsAsync(TimeSpan minAge, TimeSpan maxAge, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<int> ReconcilePendingPaymentMethodsAsync(TimeSpan minAge, TimeSpan maxAge, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class UnusedLikeCardService : ILikeCardService
    {
        public Task<LikeCardBalanceResult> GetBalanceAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<List<LikeCardCategory>> GetCategoriesAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<List<LikeCardProduct>> GetProductsAsync(IEnumerable<int> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<List<LikeCardProduct>> GetProductsByCategoryAsync(int categoryId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<List<LikeCardProduct>> GetAllProductsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<LikeCardBulkOrderResult> CreateBulkOrderAsync(string referenceId, IEnumerable<LikeCardOrderItemRequest> items, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<LikeCardBulkOrderDetailsResult> GetBulkOrderAsync(string bulkOrderId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public string DecryptSerial(string encryptedSerial) => throw new NotSupportedException();
    }

    private sealed class SuccessfulLikeCardService(int apiProductId) : ILikeCardService
    {
        public int CreateBulkOrderCalls { get; private set; }

        public Task<LikeCardBulkOrderResult> CreateBulkOrderAsync(
            string referenceId,
            IEnumerable<LikeCardOrderItemRequest> items,
            CancellationToken cancellationToken = default)
        {
            CreateBulkOrderCalls++;
            Assert.Equal(2, Assert.Single(items).Quantity);
            return Task.FromResult(new LikeCardBulkOrderResult
            {
                IsSuccess = true,
                BulkOrderId = "bulk-order"
            });
        }

        public Task<LikeCardBulkOrderDetailsResult> GetBulkOrderAsync(
            string bulkOrderId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new LikeCardBulkOrderDetailsResult
            {
                IsSuccess = true,
                Orders =
                [
                    new LikeCardOrderDetail
                    {
                        ProductId = apiProductId,
                        Serials =
                        [
                            new LikeCardSerial { SerialCode = "encrypted-1" },
                            new LikeCardSerial { SerialCode = "encrypted-2" }
                        ]
                    }
                ]
            });

        public string DecryptSerial(string encryptedSerial) => encryptedSerial;
        public Task<LikeCardBalanceResult> GetBalanceAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<List<LikeCardCategory>> GetCategoriesAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<List<LikeCardProduct>> GetProductsAsync(IEnumerable<int> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<List<LikeCardProduct>> GetProductsByCategoryAsync(int categoryId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<List<LikeCardProduct>> GetAllProductsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class InsufficientBalanceLikeCardService : ILikeCardService
    {
        public Task<LikeCardBulkOrderResult> CreateBulkOrderAsync(
            string referenceId,
            IEnumerable<LikeCardOrderItemRequest> items,
            CancellationToken cancellationToken = default) =>
            throw new LikeCardApiException("Not enough pocket money");

        public Task<LikeCardBalanceResult> GetBalanceAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<List<LikeCardCategory>> GetCategoriesAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<List<LikeCardProduct>> GetProductsAsync(IEnumerable<int> productIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<List<LikeCardProduct>> GetProductsByCategoryAsync(int categoryId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<List<LikeCardProduct>> GetAllProductsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<LikeCardBulkOrderDetailsResult> GetBulkOrderAsync(string bulkOrderId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public string DecryptSerial(string encryptedSerial) => throw new NotSupportedException();
    }

    private sealed class UnusedCardsService : ICardsService
    {
        public Task<JsonElement> GetCardsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<JsonElement> GetWalletBalanceAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<JsonElement> GetTransactionsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<CardHoldResult> HoldCardAsync(string companyCardTypeId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<CardPurchaseResult> PurchaseCardAsync(string holdId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class SuccessfulCardsService : ICardsService
    {
        public Task<CardPurchaseResult> PurchaseCardAsync(
            string holdId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new CardPurchaseResult
            {
                IsSuccess = true,
                IsProviderConfirmed = true,
                CardCode = "issued-card-code",
                HoldId = holdId,
                CardStatus = "sold"
            });

        public Task<JsonElement> GetCardsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<JsonElement> GetWalletBalanceAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<JsonElement> GetTransactionsAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<CardHoldResult> HoldCardAsync(string companyCardTypeId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class SuccessfulBeinConnectClient : IBeinConnectClient
    {
        public int Calls { get; private set; }
        public string? PlanId { get; private set; }
        public string? ClientName { get; private set; }
        public string? Phone { get; private set; }

        public Task<JsonElement> CreateSubscriptionAsync(
            string planId,
            string clientName,
            string firstName,
            string lastName,
            string phone,
            int provinceId,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            PlanId = planId;
            ClientName = clientName;
            Phone = phone;
            using var document = JsonDocument.Parse(
                $$"""{"id":"provider-subscription","province_id":{{provinceId}}}""");
            return Task.FromResult(document.RootElement.Clone());
        }

        public Task<IReadOnlyList<BeinProvince>> GetProvincesAsync(
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class TestUnitOfWork(AppData context) : IUnitOfWork
    {
        private bool transactionActive;

        public IUserPaymentMethodRepository UserPaymentMethod { get; } = new UserPaymentMethodRepository(context);
        public IOrderRepository Order { get; } = new OrderRepository(context);
        public IOrderItemRepository OrderItem { get; } = new OrderItemRepository(context);
        public IPaymentRepository Payment { get; } = new PaymentRepository(context);
        public IPaymentTransactionRepository PaymentTransaction { get; } = new PaymentTransactionRepository(context);
        public IDeliveryRepository Delivery => null!;
        public IProvinceRepository Province => null!;
        public IRegionRepository Region => null!;
        public IClientAddressRepository ClientAddress => null!;
        public IBrandRepository Brand => null!;
        public IBannerRepository Banner => null!;
        public IPlatformRepository Platform { get; } = new PlatformRepository(context);
        public IPlatformTypeRepository PlatformType => null!;
        public IPromotionRepository Promotion => null!;
        public IProductRepository Product { get; } = new ProductRepository(context);
        public ICardIssuanceRepository CardIssuance { get; } = new CardIssuanceRepository(context);
        public IBeinConnectSubscriptionRepository BeinConnectSubscription { get; } = new BeinConnectSubscriptionRepository(context);
        public IOfferRepository Offer => null!;
        public IOfferItemRepository OfferItem => null!;

        public IRepositoryBase<T> Repository<T>() where T : class =>
            typeof(T) == typeof(PaymentPaidWebhookEvent)
                ? (IRepositoryBase<T>)(object)new PaymentPaidWebhookEventRepository(context)
                : typeof(T) == typeof(UserPaymentMethod)
                ? (IRepositoryBase<T>)(object)UserPaymentMethod
                : typeof(T) == typeof(Product)
                    ? (IRepositoryBase<T>)(object)Product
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
            if (!transactionActive)
                await context.SaveChangesAsync(cancellationToken);
        }

        public async Task<TResult> ExecuteInTransactionAsync<TResult>(
            Func<CancellationToken, Task<TResult>> action,
            CancellationToken cancellationToken = default)
        {
            var result = await action(cancellationToken);
            if (!transactionActive)
                await context.SaveChangesAsync(cancellationToken);
            return result;
        }

        public async Task<TResult> ExecuteWithTransactionLockAsync<TResult>(
            Guid lockKey,
            Func<CancellationToken, Task<TResult>> action,
            CancellationToken cancellationToken = default)
        {
            if (transactionActive)
                return await action(cancellationToken);

            transactionActive = true;
            try
            {
                var result = await action(cancellationToken);
                await context.SaveChangesAsync(cancellationToken);
                return result;
            }
            finally
            {
                transactionActive = false;
            }
        }
    }
}
