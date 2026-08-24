using Hassa_Backend.Data;
using Hassa_Backend.Extensions;
using Hassa_Backend.Models.Entities.Store;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Hassa_Backend.Tests.Extensions;

public sealed class SortingTests
{
    [Fact]
    public void Default_sort_uses_updated_at_then_falls_back_to_created_at()
    {
        var updatedRecord = Record(
            "updated",
            createdAt: new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            updatedAt: new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc));
        var newlyCreatedRecord = Record(
            "created",
            createdAt: new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc));
        var oldRecord = Record(
            "old",
            createdAt: new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        var sorted = new[] { oldRecord, newlyCreatedRecord, updatedRecord }
            .AsQueryable()
            .ApplySort(sortBy: null, sortDir: null)
            .Select(record => record.Name)
            .ToList();

        Assert.Equal(["updated", "created", "old"], sorted);
    }

    [Fact]
    public void Explicit_client_sort_overrides_the_default_recency_sort()
    {
        var records = new[]
        {
            Record("Zulu", new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc)),
            Record("Alpha", new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc))
        };

        var sorted = records.AsQueryable()
            .ApplySort("name", "asc")
            .Select(record => record.Name)
            .ToList();

        Assert.Equal(["Alpha", "Zulu"], sorted);
    }

    [Fact]
    public async Task Default_sort_executes_through_the_ef_query_provider()
    {
        var options = new DbContextOptionsBuilder<AppData>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var context = new AppData(options);
        context.Brands.AddRange(
            new Brand
            {
                Id = Guid.NewGuid(),
                Title = "Created recently",
                TitleEn = "Created recently",
                CreatedAt = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc)
            },
            new Brand
            {
                Id = Guid.NewGuid(),
                Title = "Updated recently",
                TitleEn = "Updated recently",
                CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                UpdatedAt = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc)
            });
        await context.SaveChangesAsync();

        var titles = await context.Brands
            .ApplySort(sortBy: null, sortDir: null)
            .Select(brand => brand.Title)
            .ToListAsync();

        Assert.Equal(["Updated recently", "Created recently"], titles);
    }

    private static SortRecord Record(string name, DateTime createdAt, DateTime? updatedAt = null) => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        CreatedAt = createdAt,
        UpdatedAt = updatedAt
    };

    private sealed class SortRecord
    {
        public Guid Id { get; init; }
        public string Name { get; init; } = string.Empty;
        public DateTime? CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
    }
}
