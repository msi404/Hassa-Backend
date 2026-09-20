using System.Data.Common;
using Hassa_Backend.Controllers;
using Hassa_Backend.Data;
using Hassa_Backend.Models.DTOs.Accounting;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Accounting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Hassa_Backend.Tests.Accounting;

public sealed partial class AccountingServiceTests
{
    private static AppData Database() => new(new DbContextOptionsBuilder<AppData>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private static DateTime Utc(int day, int hour = 12) => new(2026, 9, day, hour, 0, 0, DateTimeKind.Utc);
    private static AccountingFilterDTO September(string? currency = "IQD") => new()
        { From = new(2026, 9, 1), To = new(2026, 9, 30), Currency = currency };
    private static AccountingService Service(AppData db) => new(db, new FixedClock());

    private static Order AddOrder(AppData db, DateTime? paidAt, string currency = "IQD",
        PaymentStatus paymentStatus = PaymentStatus.Paid, OrderStatus status = OrderStatus.Delivered,
        bool deleted = false)
    {
        var order = new Order
        {
            Id = Guid.NewGuid(), OrderNumber = Guid.NewGuid().ToString(), Currency = currency,
            CreatedAt = Utc(1).AddMonths(-1), UpdatedAt = Utc(20), PaymentStatus = paymentStatus,
            Status = status, IsDeleted = deleted
        };
        order.AddOrIncrementItem(new Product
        {
            Id = Guid.NewGuid(), Title = "Card", Currency = currency,
            Price = 100, DiscountAmount = 10, TaxAmount = 5
        }, 2);
        order.ApplyPromotion(Guid.NewGuid(), 15);
        order.SetDeliveryFee(30);
        db.Orders.Add(order);
        if (paidAt.HasValue)
            AddTransaction(db, order, paidAt.Value, deleted);
        return order;
    }

    private static void AddTransaction(AppData db, Order order, DateTime date, bool deleted = false)
        => db.PaymentTransactions.Add(new PaymentTransaction
        {
            Id = Guid.NewGuid(), OrderId = order.Id, CreatedAt = date,
            Status = PaymentTransactionStatus.Succeeded, Amount = order.TotalAmount,
            Currency = order.Currency, IsDeleted = deleted
        });

    [Fact]
    public async Task Summary_deduplicates_retries_keeps_financial_history_and_separates_currency()
    {
        await using var db = Database();
        var paid = AddOrder(db, Utc(2));
        AddTransaction(db, paid, Utc(3));
        AddOrder(db, Utc(4), deleted: true);
        AddOrder(db, Utc(5), "USD");
        AddOrder(db, Utc(6), status: OrderStatus.Cancelled);
        AddOrder(db, Utc(7), paymentStatus: PaymentStatus.Refunded, status: OrderStatus.Refunded);
        AddOrder(db, null, paymentStatus: PaymentStatus.Pending);
        AddOrder(db, null); // No reliable paid date; do not invent one from UpdatedAt.
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var result = await Service(db).GetSummaryAsync(September(null));
        var iqd = Assert.Single(result.Totals, x => x.Currency == "IQD");
        Assert.Equal(3, iqd.PaidOrders);
        Assert.Equal(2, iqd.SalesOrders);
        Assert.Equal(1, iqd.ExcludedPaidOrders);
        Assert.Equal(400, iqd.GrossSales);
        Assert.Equal(70, iqd.Discounts);
        Assert.Equal(330, iqd.NetSales);
        Assert.Equal(20, iqd.Tax);
        Assert.Equal(60, iqd.DeliveryCharges);
        Assert.Equal(410, iqd.SalesOrderValue);
        Assert.Equal(615, iqd.PaidOrderValue);
        Assert.Equal(205, iqd.AverageSalesOrderValue);
        Assert.Null(iqd.GrossProfit);
        Assert.False(iqd.GrossProfitAvailable);
        Assert.Contains("Historical purchase costs", iqd.GrossProfitUnavailableReason);
        Assert.Equal(1, result.PaidOrdersWithoutPaymentDate);
        Assert.Equal(200, Assert.Single(result.Totals, x => x.Currency == "USD").GrossSales);
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Baghdad_boundaries_daily_monthly_and_paginated_totals_reconcile()
    {
        await using var db = Database();
        AddOrder(db, new DateTime(2026, 8, 31, 20, 59, 59, DateTimeKind.Utc));
        var first = AddOrder(db, new DateTime(2026, 8, 31, 21, 0, 0, DateTimeKind.Utc));
        AddTransaction(db, first, Utc(15));
        AddOrder(db, new DateTime(2026, 9, 30, 20, 59, 59, DateTimeKind.Utc));
        AddOrder(db, new DateTime(2026, 9, 30, 21, 0, 0, DateTimeKind.Utc));
        await db.SaveChangesAsync();
        var service = Service(db);
        var daily = await service.GetSalesAsync(new()
            { From = new(2026, 9, 1), To = new(2026, 9, 30) });
        var monthly = await service.GetSalesAsync(new()
            { From = new(2026, 9, 1), To = new(2026, 9, 30), Granularity = AccountingGranularity.Monthly });
        var summary = Assert.Single((await service.GetSummaryAsync(September())).Totals);
        var page = await service.GetPaidOrdersAsync(new()
            { From = new(2026, 9, 1), To = new(2026, 9, 30), PageSize = 1, PageNumber = 2 });
        Assert.Equal(30, daily.Buckets.Count);
        Assert.Equal(1, daily.Buckets[0].Totals.PaidOrders);
        Assert.Equal(0, daily.Buckets[14].Totals.PaidOrders);
        Assert.Equal(1, daily.Buckets[^1].Totals.PaidOrders);
        Assert.Equal(2, summary.PaidOrders);
        Assert.Equal(summary.GrossSales, daily.Buckets.Sum(x => x.Totals.GrossSales));
        Assert.Equal(summary.GrossSales, Assert.Single(monthly.Buckets).Totals.GrossSales);
        Assert.All(daily.Buckets.Concat(monthly.Buckets), bucket =>
        {
            Assert.Null(bucket.Totals.GrossProfit);
            Assert.False(bucket.Totals.GrossProfitAvailable);
            Assert.False(string.IsNullOrWhiteSpace(bucket.Totals.GrossProfitUnavailableReason));
        });
        Assert.Equal(2, page.Orders.TotalCount);
        Assert.Equal(first.Id, Assert.Single(page.Orders.Items).Id);
    }

    [Fact]
    public async Task Empty_report_defaults_to_Baghdad_month_and_zero_fills_selected_currency()
    {
        await using var db = Database();
        var service = Service(db);
        var summary = await service.GetSummaryAsync(new());
        Assert.Equal(new DateOnly(2026, 9, 1), summary.Period.From);
        Assert.Equal(new DateOnly(2026, 9, 21), summary.Period.To);
        Assert.Equal(0, Assert.Single(summary.Totals).PaidOrders);
        var series = await service.GetSalesAsync(new());
        Assert.Equal(21, series.Buckets.Count);
        Assert.All(series.Buckets, x => Assert.Equal(0, x.Totals.GrossSales));
    }

    [Fact]
    public async Task Inventory_counts_products_and_excludes_deleted_rows_without_inventing_units()
    {
        await using var db = Database();
        db.Products.AddRange(
            new Product { Id = Guid.NewGuid(), Title = "A", Source = ProductSource.Nojoom, IsPublished = true },
            new Product { Id = Guid.NewGuid(), Title = "B", Source = ProductSource.Nojoom, OutOfStock = true },
            new Product { Id = Guid.NewGuid(), Title = "C", Source = ProductSource.LikeCard },
            new Product { Id = Guid.NewGuid(), Title = "D", Source = ProductSource.Nojoom, IsDeleted = true });
        await db.SaveChangesAsync();
        var result = await Service(db).GetInventoryAsync(new() { Source = ProductSource.Nojoom, PageSize = 1 });
        Assert.Equal(2, result.ProductCount);
        Assert.Equal(1, result.AvailableProductCount);
        Assert.Equal(1, result.OutOfStockProductCount);
        Assert.Equal(1, result.PublishedProductCount);
        Assert.Equal(2, result.Products.TotalCount);
        Assert.Null(Assert.Single(result.Products.Items).QuantityOnHand);
        Assert.Null(Assert.Single(result.Products.Items).StocktakeVariance);
        Assert.False(result.StocktakingAvailable);
    }

    [Fact]
    public async Task Invalid_filters_return_bad_request_and_service_rejects_unbounded_ranges()
    {
        await using var db = Database();
        var service = Service(db);
        var controller = new AccountingController(service);
        var response = await controller.GetSummary(new() { From = new(2026, 9, 30), To = new(2026, 9, 1) }, default);
        var bad = Assert.IsType<BadRequestObjectResult>(response.Result);
        Assert.False(Assert.IsType<BaseResponse<AccountingSummaryDTO>>(bad.Value).IsSuccess);
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetSummaryAsync(new()
            { From = new(2025, 1, 1), To = new(2026, 9, 1) }));
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetSummaryAsync(new() { Currency = "US$" }));
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetPaidOrdersAsync(new() { PageSize = 101 }));
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetPaidOrdersAsync(new() { PageNumber = int.MaxValue }));
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetSalesAsync(new() { Granularity = (AccountingGranularity)99 }));
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetInventoryAsync(new() { Source = (ProductSource)99 }));
    }

    [Theory]
    [InlineData("summary")]
    [InlineData("sales")]
    [InlineData("paid-orders")]
    [InlineData("inventory")]
    [InlineData("order-details")]
    public async Task Queries_translate_to_Postgres_without_connecting_to_a_database(string endpoint)
    {
        var capture = new CaptureSql();
        await using var db = new AppData(new DbContextOptionsBuilder<AppData>()
            .UseNpgsql("Host=127.0.0.1;Database=not_used;Username=not_used")
            .AddInterceptors(new SuppressConnection(), capture).Options);
        var service = Service(db);
        await Assert.ThrowsAsync<SqlCaptured>(() => endpoint switch
        {
            "summary" => service.GetSummaryAsync(September()),
            "sales" => service.GetSalesAsync(new() { From = new(2026, 9, 1), To = new(2026, 9, 30) }),
            "paid-orders" => service.GetPaidOrdersAsync(new()),
            "order-details" => service.GetOrderDetailsAsync(Guid.NewGuid()),
            _ => service.GetInventoryAsync(new())
        });
        Assert.Contains("SELECT", capture.Sql);
        if (endpoint is "summary" or "sales")
        {
            Assert.Contains("GROUP BY", capture.Sql);
            Assert.Contains("min(", capture.Sql);
            Assert.Contains("LEFT JOIN", capture.Sql);
            Assert.DoesNotContain("GatewayResponse", capture.Sql);
        }
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 9, 20, 22, 0, 0, TimeSpan.Zero);
    }

    private sealed class SqlCaptured : Exception;
    private sealed class SuppressConnection : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
            => ValueTask.FromResult(InterceptionResult.Suppress());
    }
    private sealed class CaptureSql : DbCommandInterceptor
    {
        public string Sql { get; private set; } = string.Empty;
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Sql = command.CommandText;
            throw new SqlCaptured();
        }
    }
}
