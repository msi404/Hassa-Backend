using Hassa_Backend.Models.Boxy;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services;
using Hassa_Backend.Services.Deliveries;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Hassa_Backend.Tests.Payments;

public sealed partial class UserPaymentMethodServiceTests
{
    [Theory]
    [InlineData(ProductSource.Nojoom, ProductType.Device, 4500, 4500)]
    [InlineData(ProductSource.Nojoom, ProductType.DevicePremium, 4500, 4500)]
    [InlineData(ProductSource.Nojoom, ProductType.Card, 4500, 0)]
    [InlineData(ProductSource.LikeCard, ProductType.Device, 4500, 0)]
    [InlineData(ProductSource.Nojoom, ProductType.Device, -100, 0)]
    public async Task Cart_returns_configured_delivery_fee_and_total_before_checkout(
        ProductSource source, ProductType type, int configuredFee, int expectedFee)
    {
        await using var fixture = CreateFixture();
        ConfigureCurrentUser(Guid.NewGuid());
        var product = new Product
        {
            Id = Guid.NewGuid(), Title = "Cart product", Source = source, ProductType = type,
            Currency = "IQD", Price = 10_000, IsPublished = true, CartLimit = 5,
            BrandId = Guid.NewGuid(), PlatformId = Guid.NewGuid(),
            CardActualPrice = 10, CardCurrency = "USD"
        };
        fixture.Context.Products.Add(product);
        await fixture.Context.SaveChangesAsync();
        fixture.Context.ChangeTracker.Clear();
        var dispatch = new BoxyDeliveryDispatchService(fixture.Context, null!,
            Options.Create(new BoxyOptions { DeliveryFee = configuredFee }),
            NullLogger<BoxyDeliveryDispatchService>.Instance);
        var service = new CartService(fixture.UnitOfWork, new NoCartReservationService(), dispatch);

        var added = await service.AddItemAsync(new AddCartItemDTO { ProductId = product.Id, Quantity = 2 });
        Assert.Equal(expectedFee, added.DeliveryFee);
        Assert.Equal(20_000 + expectedFee, added.TotalAmount);

        fixture.Context.ChangeTracker.Clear();
        var loaded = await service.GetCartAsync();
        Assert.NotNull(loaded);
        Assert.Equal(expectedFee, loaded.DeliveryFee);
        Assert.Equal(20_000 + expectedFee, loaded.TotalAmount);

        var updated = await service.UpdateItemAsync(Assert.Single(loaded.OrderItems).Id!.Value, 3);
        Assert.NotNull(updated);
        Assert.Equal(expectedFee, updated.DeliveryFee);
        Assert.Equal(30_000 + expectedFee, updated.TotalAmount);
    }

    [Fact]
    public async Task Removing_last_device_removes_delivery_fee_from_remaining_cart()
    {
        await using var fixture = CreateFixture();
        ConfigureCurrentUser(Guid.NewGuid());
        var device = new Product
        {
            Id = Guid.NewGuid(), Title = "Device", Source = ProductSource.Nojoom,
            ProductType = ProductType.Device, Currency = "IQD", Price = 10_000,
            IsPublished = true, BrandId = Guid.NewGuid(), PlatformId = Guid.NewGuid()
        };
        var card = new Product
        {
            Id = Guid.NewGuid(), Title = "Card", Source = ProductSource.Nojoom,
            ProductType = ProductType.Card, Currency = "IQD", Price = 5_000,
            IsPublished = true, BrandId = Guid.NewGuid(), PlatformId = Guid.NewGuid()
        };
        fixture.Context.Products.AddRange(device, card);
        await fixture.Context.SaveChangesAsync();
        var dispatch = new BoxyDeliveryDispatchService(fixture.Context, null!,
            Options.Create(new BoxyOptions { DeliveryFee = 4500 }),
            NullLogger<BoxyDeliveryDispatchService>.Instance);
        var service = new CartService(fixture.UnitOfWork, new NoCartReservationService(), dispatch);
        var added = await service.AddItemAsync(new AddCartItemDTO { ProductId = device.Id });
        var deviceItemId = Assert.Single(added.OrderItems).Id!.Value;
        var mixed = await service.AddItemAsync(new AddCartItemDTO { ProductId = card.Id });
        Assert.Equal(4500, mixed.DeliveryFee);
        Assert.Equal(19_500, mixed.TotalAmount);

        var remaining = await service.RemoveItemAsync(deviceItemId);
        Assert.NotNull(remaining);
        Assert.Equal(0, remaining.DeliveryFee);
        Assert.Equal(5000, remaining.TotalAmount);
    }
}
