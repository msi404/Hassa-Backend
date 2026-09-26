using FluentValidation;
using Hassa_Backend.Data;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Repositories;
using Hassa_Backend.Services;
using Hassa_Backend.Validators.Store;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Hassa_Backend.Tests.Store;

public sealed class PlatformTypeOrderingTests
{
    [Theory]
    [InlineData(null, null, "Alpha", "Zulu", "Middle")]
    [InlineData("orderIndex", "ASC", "Alpha", "Zulu", "Middle")]
    [InlineData("OrderIndex", "desc", "Middle", "Alpha", "Zulu")]
    [InlineData("NameEn", "asc", "Alpha", "Middle", "Zulu")]
    public async Task List_sorts_before_pagination_and_keeps_equal_positions_stable(
        string? sortBy, string? sortDir, string first, string second, string third)
    {
        await using var db = Database();
        db.PlatformTypes.AddRange(
            Type(3, "Middle", 20), Type(2, "Zulu", 10), Type(1, "Alpha", 10),
            new PlatformType { Id = Guid.NewGuid(), Name = "Deleted", NameEn = "Deleted", IsDeleted = true });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var service = Service(db);
        var filter = new PlatformTypeFilterDTO { PageSize = 2, SortBy = sortBy, SortDir = sortDir };

        var page1 = await service.GetAll(filter);
        filter.PageNumber = 2;
        var page2 = await service.GetAll(filter);
        var items = page1.Items.Concat(page2.Items).Cast<PlatformTypeDTO>().ToList();

        Assert.Equal(3, page1.TotalCount);
        Assert.Equal(2, page1.Items.Count);
        Assert.Single(page2.Items);
        Assert.Equal(new[] { first, second, third }, items.Select(type => type.NameEn));
        Assert.Equal(new[] { 10, 10, 20 }, items.Select(type => type.OrderIndex).Order());
    }

    [Fact]
    public async Task Saved_position_is_returned_and_omitted_update_preserves_it()
    {
        await using var db = Database();
        var service = Service(db);
        var created = await service.Create(new() { Name = "Games", NameEn = "Games", OrderIndex = 30 });
        var id = created.Id!.Value;
        Assert.Equal(30, created.OrderIndex);

        await service.Update(id, new() { Name = "Renamed", NameEn = "Renamed" });
        db.ChangeTracker.Clear();
        Assert.Equal(30, (await service.GetById(id))!.OrderIndex);

        await service.Update(id, new() { Name = "Renamed", NameEn = "Renamed", OrderIndex = 0 });
        db.ChangeTracker.Clear();
        Assert.Equal(0, (await service.GetById(id))!.OrderIndex);
    }

    [Fact]
    public async Task Negative_positions_are_rejected_without_changing_stored_position()
    {
        await using var db = Database();
        var service = Service(db);
        await Assert.ThrowsAsync<ValidationException>(() => service.Create(
            new() { Name = "Invalid", NameEn = "Invalid", OrderIndex = -1 }));
        Assert.Empty(db.PlatformTypes);

        var created = await service.Create(new() { Name = "Games", NameEn = "Games", OrderIndex = 10 });
        await Assert.ThrowsAsync<ValidationException>(() => service.Update(created.Id!.Value,
            new() { Name = "Invalid", NameEn = "Invalid", OrderIndex = -1 }));
        db.ChangeTracker.Clear();
        Assert.Equal(10, (await service.GetById(created.Id!.Value))!.OrderIndex);
    }

    private static PlatformType Type(int id, string name, int position) => new()
    {
        Id = Guid.Parse($"00000000-0000-0000-0000-{id:D12}"),
        Name = name, NameEn = name, OrderIndex = position,
        // Newer records deliberately have larger indexes: recency must not win.
        CreatedAt = new DateTime(2026, 1, id, 0, 0, 0, DateTimeKind.Utc)
    };

    private static AppData Database() => new(new DbContextOptionsBuilder<AppData>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);

    private static PlatformTypeService Service(AppData db)
    {
        var unitOfWork = new UnitOfWork(db,
            orderRepository: null!, orderItemRepository: null!, paymentRepository: null!,
            paymentTransactionRepository: null!, deliveryRepository: null!, provinceRepository: null!,
            regionRepository: null!, clientAddressRepository: null!, userPaymentMethodRepository: null!,
            brandRepository: null!, bannerRepository: null!, platformRepository: null!,
            platformTypeRepository: new Lazy<IPlatformTypeRepository>(() => new PlatformTypeRepository(db)),
            promotionRepository: null!, productRepository: null!, cardIssuanceRepository: null!,
            beinConnectSubscriptionRepository: null!, offerRepository: null!, offerItemRepository: null!);
        return new(unitOfWork, new PlatformTypeCreateDTOValidator(), new PlatformTypeUpdateDTOValidator());
    }
}
