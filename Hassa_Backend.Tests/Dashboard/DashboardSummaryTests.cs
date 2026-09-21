using System.Data;
using System.Data.Common;
using System.Reflection;
using Hassa_Backend.ActionFilters;
using Hassa_Backend.Controllers;
using Hassa_Backend.Data;
using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Repositories;
using Hassa_Backend.Services;
using Hassa_Backend.Services.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Hassa_Backend.Tests.Dashboard;

public sealed class DashboardSummaryTests
{
    private static AppData Database() => new(new DbContextOptionsBuilder<AppData>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private static DateTime Utc(int day, int hour = 12) => new(2026, 9, day, hour, 0, 0, DateTimeKind.Utc);
    private static DashboardService Service(AppData db) => new(db, new FixedClock());
    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 9, 21, 22, 0, 0, TimeSpan.Zero);
    }

    private static Order AddOrder(AppData db, DateTime? created = null, string currency = "IQD",
        PaymentStatus paid = PaymentStatus.Paid, PaymentType? type = PaymentType.CreditCard,
        DeliveryStatus? delivery = DeliveryStatus.Delivered, Product? product = null)
    {
        product ??= new Product { Id = Guid.NewGuid(), Title = "Item", Price = 100, Currency = currency };
        var item = OrderItem.FromProduct(product, 3);
        item.Product = product;
        var order = new Order
        {
            Id = Guid.NewGuid(), OrderNumber = Guid.NewGuid().ToString(), CreatedAt = created ?? Utc(21),
            Status = OrderStatus.Delivered, PaymentStatus = paid, Currency = currency, OrderItems = [item]
        };
        order.RecalculateTotals();
        order.SetDeliveryFee(7);
        if (type.HasValue)
        {
            var payment = new Payment
            {
                Id = Guid.NewGuid(), OrderId = order.Id, Order = order, PaymentType = type.Value,
                PaymentStatus = paid, CreatedAt = Utc(1).AddMonths(-2), Amount = order.TotalAmount
            };
            order.PaymentId = payment.Id;
            order.Payment = payment;
        }
        if (delivery.HasValue)
        {
            order.Delivery = new Delivery { Id = Guid.NewGuid(), Status = delivery.Value, CreatedAt = Utc(1).AddMonths(1) };
            order.DeliveryId = order.Delivery.Id;
        }
        db.Orders.Add(order);
        return order;
    }

    private static OrderService Orders(AppData db)
    {
        var unitOfWork = new UnitOfWork(db, new Lazy<IOrderRepository>(() => new OrderRepository(db)),
            null!, null!, null!, null!, null!, null!,
            null!, null!, null!, null!, null!, null!,
            null!, null!, null!, null!, null!, null!);
        return new(unitOfWork, null!, null!, null!);
    }

    [Fact]
    public async Task Combined_filters_and_paginated_orders_select_the_same_orders_without_multiplying_totals()
    {
        await using var db = Database();
        var product = new Product { Id = Guid.NewGuid(), Title = "Shared item", Price = 100, Currency = "IQD" };
        for (var i = 0; i < 8; i++)
        {
            var order = AddOrder(db, Utc(21, i), type: PaymentType.Cash, product: product);
            // Historical attempts must not affect the current linked payment type.
            db.Payments.Add(new Payment { Id = Guid.NewGuid(), OrderId = order.Id, PaymentType = PaymentType.CreditCard });
            db.Payments.Add(new Payment { Id = Guid.NewGuid(), OrderId = order.Id, PaymentType = PaymentType.Cash });
        }
        AddOrder(db, paid: PaymentStatus.Pending, type: PaymentType.Cash);
        AddOrder(db, type: PaymentType.Cash, delivery: DeliveryStatus.Pending);
        AddOrder(db, type: PaymentType.CreditCard);
        AddOrder(db, type: PaymentType.Cash).Status = OrderStatus.Processing;
        AddOrder(db, Utc(20, 20), type: PaymentType.Cash);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var filter = new OrderSelectionFilterDTO
        {
            From = new(2026, 9, 21), To = new(2026, 9, 21), OrderStatus = OrderStatus.Delivered,
            PaymentStatus = PaymentStatus.Paid, PaymentType = PaymentType.Cash, DeliveryStatus = DeliveryStatus.Delivered
        };

        var result = await Service(db).GetSummaryAsync(filter);
        var listFilter = new OrderFilterDTO
        {
            From = filter.From, To = filter.To, OrderStatus = filter.OrderStatus, PaymentStatus = filter.PaymentStatus,
            PaymentType = filter.PaymentType, DeliveryStatus = filter.DeliveryStatus, PageSize = 6, SortByDate = OrderDateSort.Newest
        };
        var first = await Orders(db).GetAll(listFilter);
        listFilter.PageNumber = 2;
        var second = await Orders(db).GetAll(listFilter);

        Assert.Equal(8, result.OrdersCount);
        Assert.Equal(8 * 307m, Assert.Single(result.PaidOrderValueByCurrency).TotalAmount);
        Assert.Equal(1, result.ProductsCount);
        Assert.Equal(8, result.DeliveriesCount);
        Assert.Equal(8, Assert.Single(result.OrdersTrend).OrdersCount);
        Assert.Equal(8, first.TotalCount);
        Assert.Equal(6, first.Items.Count);
        Assert.Equal(2, second.Items.Count);
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Uses_stored_totals_separates_currencies_and_counts_distinct_products_and_deliveries()
    {
        await using var db = Database();
        var first = AddOrder(db);
        var duplicateProductItem = OrderItem.FromProduct(first.OrderItems.Single().Product, 2);
        duplicateProductItem.Product = first.OrderItems.Single().Product;
        first.OrderItems.Add(duplicateProductItem);
        db.OrderItems.Add(duplicateProductItem);
        var second = AddOrder(db, product: first.OrderItems.First().Product);
        second.Delivery = first.Delivery;
        second.DeliveryId = first.DeliveryId;
        AddOrder(db, currency: "USD");
        AddOrder(db, paid: PaymentStatus.Pending, delivery: null);
        AddOrder(db).IsDeleted = true;
        // A stored total different from item arithmetic must be used verbatim.
        db.Entry(first).Property(o => o.TotalAmount).CurrentValue = 123.45m;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        var result = await Service(db).GetSummaryAsync(new());

        Assert.Equal(4, result.OrdersCount);
        Assert.Equal(430.45m, Assert.Single(result.PaidOrderValueByCurrency, x => x.Currency == "IQD").TotalAmount);
        Assert.Equal(307m, Assert.Single(result.PaidOrderValueByCurrency, x => x.Currency == "USD").TotalAmount);
        Assert.Equal(3, result.ProductsCount);
        Assert.Equal(2, result.DeliveriesCount);
    }

    [Fact]
    public async Task Baghdad_dates_are_inclusive_and_zero_days_are_filled()
    {
        await using var db = Database();
        AddOrder(db, Utc(20, 21).AddTicks(-1)); // Sep 20 23:59:59.9999999 Baghdad
        AddOrder(db, Utc(20, 21));
        AddOrder(db, Utc(21, 21).AddTicks(-1));
        AddOrder(db, Utc(23, 21).AddTicks(-1));
        AddOrder(db, Utc(23, 21)); // Sep 24, outside range
        await db.SaveChangesAsync();

        var result = await Service(db).GetSummaryAsync(new() { From = new(2026, 9, 21), To = new(2026, 9, 23) });

        Assert.Equal(3, result.OrdersCount);
        Assert.Equal(new[] { 2, 0, 1 }, result.OrdersTrend.Select(x => x.OrdersCount));
        Assert.Equal(new DateOnly(2026, 9, 21), result.OrdersTrend[0].Date);
        Assert.Equal(new DateOnly(2026, 9, 23), result.OrdersTrend[^1].Date);
    }

    [Theory]
    [InlineData(null, null, 16, 22, 4)]
    [InlineData(21, null, 21, 22, 2)]
    [InlineData(null, 20, 14, 20, 2)]
    [InlineData(25, null, 25, 25, 0)]
    public async Task Trend_defaults_do_not_limit_open_ended_aggregate_totals(int? from, int? to, int firstDay, int lastDay, int count)
    {
        await using var db = Database();
        AddOrder(db, Utc(1));
        AddOrder(db, Utc(19));
        AddOrder(db, Utc(21));
        AddOrder(db, Utc(23));
        await db.SaveChangesAsync();
        var result = await Service(db).GetSummaryAsync(new()
        {
            From = from.HasValue ? new DateOnly(2026, 9, from.Value) : null,
            To = to.HasValue ? new DateOnly(2026, 9, to.Value) : null
        });
        Assert.Equal(count, result.OrdersCount);
        Assert.Equal(new DateOnly(2026, 9, firstDay), result.OrdersTrend[0].Date);
        Assert.Equal(new DateOnly(2026, 9, lastDay), result.OrdersTrend[^1].Date);
        Assert.Equal(new FixedClock().GetUtcNow().UtcDateTime, result.GeneratedAtUtc);
    }

    [Fact]
    public async Task Missing_or_deleted_links_do_not_match_related_filters_and_null_dates_do_not_enter_trend()
    {
        await using var db = Database();
        AddOrder(db, type: null, delivery: null);
        var deleted = AddOrder(db);
        deleted.Payment!.IsDeleted = true;
        deleted.Delivery!.IsDeleted = true;
        var undated = AddOrder(db, type: null, delivery: null);
        undated.CreatedAt = null;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var all = await Service(db).GetSummaryAsync(new());
        Assert.Equal(3, all.OrdersCount);
        Assert.Equal(0, all.DeliveriesCount);
        Assert.Equal(2, all.OrdersTrend.Sum(x => x.OrdersCount));
        Assert.Equal(0, (await Service(db).GetSummaryAsync(new() { PaymentType = PaymentType.CreditCard })).OrdersCount);
        var none = await Service(db).GetSummaryAsync(new() { DeliveryStatus = DeliveryStatus.Delivered });
        Assert.Equal(0, none.OrdersCount);
        Assert.Equal(0, none.ProductsCount);
        Assert.Empty(none.PaidOrderValueByCurrency);
        Assert.Equal(7, none.OrdersTrend.Count);
        Assert.All(none.OrdersTrend, x => Assert.Equal(0, x.OrdersCount));
    }

    [Fact]
    public async Task Empty_database_and_invalid_filters_are_handled()
    {
        await using var db = Database();
        var service = Service(db);
        var empty = await service.GetSummaryAsync(new());
        Assert.Equal(0, empty.OrdersCount);
        Assert.Empty(empty.PaidOrderValueByCurrency);
        Assert.Equal(7, empty.OrdersTrend.Count);
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetSummaryAsync(new() { From = new(2026, 9, 22), To = new(2026, 9, 1) }));
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetSummaryAsync(new() { PaymentType = (PaymentType)99 }));
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetSummaryAsync(new() { OrderStatus = (OrderStatus)99 }));
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetSummaryAsync(new() { PaymentStatus = (PaymentStatus)99 }));
        await Assert.ThrowsAsync<ArgumentException>(() => service.GetSummaryAsync(new() { DeliveryStatus = (DeliveryStatus)99 }));
        await Assert.ThrowsAsync<ArgumentException>(() => Orders(db).GetAll(new() { Status = OrderStatus.Pending, OrderStatus = OrderStatus.Delivered }));
    }

    [Fact]
    public async Task Legacy_status_alias_matches_new_order_status_filter()
    {
        await using var db = Database();
        AddOrder(db);
        AddOrder(db).Status = OrderStatus.Processing;
        await db.SaveChangesAsync();
        var legacy = await Orders(db).GetAll(new() { Status = OrderStatus.Delivered });
        var canonical = await Orders(db).GetAll(new() { OrderStatus = OrderStatus.Delivered });
        Assert.Equal(1, legacy.TotalCount);
        Assert.Equal(legacy.TotalCount, canonical.TotalCount);
    }

    [Fact]
    public void Summary_requires_authentication_and_dynamic_dashboard_permission()
    {
        var type = typeof(DashboardController);
        Assert.NotNull(type.GetCustomAttribute<AuthorizeAttribute>());
        Assert.Equal(typeof(DynamicAuthActionFilter), type.GetCustomAttribute<ServiceFilterAttribute>()!.ServiceType);
        Assert.NotNull(type.GetMethod("GetSummary"));
    }

    [Fact]
    public async Task All_five_queries_translate_to_PostgreSQL_aggregates_without_loading_orders()
    {
        var capture = new CaptureAggregates();
        await using var db = new AppData(new DbContextOptionsBuilder<AppData>()
            .UseNpgsql("Host=127.0.0.1;Database=unused;Username=unused")
            .AddInterceptors(new SuppressConnection(), capture).Options);
        await Service(db).GetSummaryAsync(new()
        {
            From = new(2026, 9, 21), To = new(2026, 9, 22), OrderStatus = OrderStatus.Delivered,
            PaymentStatus = PaymentStatus.Paid, PaymentType = PaymentType.Cash, DeliveryStatus = DeliveryStatus.Delivered
        });
        Assert.Equal(5, capture.Statements.Count);
        Assert.Contains(capture.Statements, sql => sql.Contains("sum(") && sql.Contains("GROUP BY"));
        Assert.Contains(capture.Statements, sql => sql.Contains("DISTINCT") && sql.Contains("ProductId"));
        Assert.Contains(capture.Statements, sql => sql.Contains("AT TIME ZONE 'Asia/Baghdad'") && sql.Contains("GROUP BY"));
        Assert.All(capture.Statements, sql =>
        {
            Assert.DoesNotContain("LIMIT", sql);
            Assert.DoesNotContain("PaymentTransactions", sql);
            Assert.DoesNotContain("GatewayResponse", sql);
        });
    }

    private sealed class SuppressConnection : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
            => ValueTask.FromResult(InterceptionResult.Suppress());
    }
    private sealed class CaptureAggregates : DbCommandInterceptor
    {
        public List<string> Statements { get; } = [];
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Statements.Add(command.CommandText);
            var table = new DataTable();
            if (command.CommandText.Contains("GROUP BY"))
            {
                table.Columns.Add("Key", command.CommandText.Contains("AT TIME ZONE") ? typeof(DateTime) : typeof(string));
                table.Columns.Add("Value", command.CommandText.Contains("AT TIME ZONE") ? typeof(int) : typeof(decimal));
            }
            else
            {
                table.Columns.Add("Count", typeof(int));
                table.Rows.Add(0);
            }
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(table.CreateDataReader()));
        }
    }
}
