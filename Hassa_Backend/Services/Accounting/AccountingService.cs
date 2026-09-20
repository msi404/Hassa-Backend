using Hassa_Backend.Data;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Accounting;
using Hassa_Backend.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services.Accounting;

/// <summary>Read-only operational reporting. No estimates of missing costs or physical stock.</summary>
public sealed partial class AccountingService(AppData db, TimeProvider clock)
{
    private static readonly string[] Notes =
    [
        "Current-state paid-order reporting, not an accounting ledger or payment settlement report. Refunds or later status changes can restate past periods.",
        "Paid orders count each currently paid order once. Sales exclude Draft, Cancelled, Rejected and Refunded orders. Uncollected cash-on-delivery orders are excluded.",
        "Gross sales are order subtotals before discounts, tax and delivery. Net sales deduct discounts. Tax and delivery charges are shown separately.",
        "Soft-deleted financial records remain included. Orders without a successful payment timestamp are excluded from periods; their count covers all dates for the selected currency.",
        "Gross profit and cost of goods sold are unavailable because historical purchase costs and currency conversion rates are not recorded. CardActualPrice is not a historical cost basis."
    ];

    public async Task<AccountingSummaryDTO> GetSummaryAsync(AccountingFilterDTO filter, CancellationToken ct = default)
    {
        var window = ResolveWindow(filter);
        var query = InPeriod(PaidOrders(window.Currency), window);
        var totals = await Aggregate(query).OrderBy(x => x.Currency).ToListAsync(ct);
        if (totals.Count == 0 && window.Currency is not null)
            totals.Add(new AccountingTotalsDTO { Currency = window.Currency });
        return new(window.Period, clock.GetUtcNow().UtcDateTime, totals,
            await MissingDatesAsync(window.Currency, ct), Notes);
    }

    public async Task<AccountingSalesDTO> GetSalesAsync(AccountingSalesFilterDTO filter, CancellationToken ct = default)
    {
        if (!Enum.IsDefined(filter.Granularity))
            throw new ArgumentException("Granularity must be Daily (0) or Monthly (1).");
        var window = ResolveWindow(filter);
        var query = InPeriod(PaidOrders(window.Currency), window);
        // Aggregate in SQL; only compact daily currency totals are materialized.
        var daily = await query.GroupBy(x => new { Day = x.PaidAtUtc!.Value.AddHours(3).Date, x.Currency })
            .Select(g => new
            {
                g.Key.Day,
                Totals = new AccountingTotalsDTO
                {
                    Currency = g.Key.Currency,
                    PaidOrders = g.Count(), SalesOrders = g.Count(x => x.IncludedInSales),
                    PaidOrderValue = g.Sum(x => x.OrderValue),
                    GrossSales = g.Sum(x => x.IncludedInSales ? x.GrossSales : 0),
                    Discounts = g.Sum(x => x.IncludedInSales ? x.Discounts : 0),
                    NetSales = g.Sum(x => x.IncludedInSales ? x.NetSales : 0),
                    Tax = g.Sum(x => x.IncludedInSales ? x.Tax : 0),
                    DeliveryCharges = g.Sum(x => x.IncludedInSales ? x.DeliveryCharges : 0),
                    SalesOrderValue = g.Sum(x => x.IncludedInSales ? x.OrderValue : 0)
                }
            }).ToListAsync(ct);
        var monthly = filter.Granularity == AccountingGranularity.Monthly;
        var grouped = daily.GroupBy(x => (Start: monthly
                ? new DateOnly(x.Day.Year, x.Day.Month, 1) : DateOnly.FromDateTime(x.Day), x.Totals.Currency))
            .ToDictionary(g => g.Key, g => Sum(g.Key.Currency, g.Select(x => x.Totals)));
        var currencies = window.Currency is not null ? [window.Currency]
            : daily.Select(x => x.Totals.Currency).Distinct().Order().ToArray();
        var buckets = new List<AccountingSalesBucketDTO>();
        var start = monthly ? new DateOnly(window.From.Year, window.From.Month, 1) : window.From;
        for (var date = start; date <= window.To; date = monthly ? date.AddMonths(1) : date.AddDays(1))
            foreach (var currency in currencies)
                buckets.Add(new(date, grouped.GetValueOrDefault((date, currency))
                    ?? new AccountingTotalsDTO { Currency = currency }));
        return new(window.Period, filter.Granularity, clock.GetUtcNow().UtcDateTime, buckets,
            await MissingDatesAsync(window.Currency, ct), Notes);
    }

    public async Task<AccountingPaidOrdersDTO> GetPaidOrdersAsync(AccountingPaidOrdersFilterDTO filter, CancellationToken ct = default)
    {
        ValidatePaging(filter.PageNumber, filter.PageSize);
        var window = ResolveWindow(filter);
        var query = InPeriod(PaidOrders(window.Currency), window);
        var count = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.PaidAtUtc).ThenBy(x => x.Id)
            .Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize).ToListAsync(ct);
        var userIds = items.Select(x => x.UserId).Distinct().ToArray();
        var customers = await Customers().Where(x => userIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        foreach (var item in items) item.Customer = customers.GetValueOrDefault(item.UserId);
        return new(window.Period, clock.GetUtcNow().UtcDateTime,
            new(items, filter.PageNumber, filter.PageSize, count), await MissingDatesAsync(window.Currency, ct), Notes);
    }

    public async Task<AccountingInventoryDTO> GetInventoryAsync(AccountingInventoryFilterDTO filter, CancellationToken ct = default)
    {
        ValidatePaging(filter.PageNumber, filter.PageSize);
        if (filter.Source.HasValue && !Enum.IsDefined(filter.Source.Value)
            || filter.ProductType.HasValue && !Enum.IsDefined(filter.ProductType.Value))
            throw new ArgumentException("Invalid inventory source or product type.");
        var query = db.Products.AsNoTracking();
        if (filter.Source.HasValue) query = query.Where(x => x.Source == filter.Source.Value);
        if (filter.ProductType.HasValue) query = query.Where(x => x.ProductType == filter.ProductType.Value);
        if (filter.OutOfStock.HasValue) query = query.Where(x => x.OutOfStock == filter.OutOfStock.Value);
        if (filter.IsPublished.HasValue) query = query.Where(x => x.IsPublished == filter.IsPublished.Value);
        var counts = await query.GroupBy(x => 1).Select(g => new
        {
            Total = g.Count(), Available = g.Count(x => !x.OutOfStock),
            OutOfStock = g.Count(x => x.OutOfStock), Published = g.Count(x => x.IsPublished)
        }).SingleOrDefaultAsync(ct);
        var items = await query.OrderBy(x => x.Title).ThenBy(x => x.Id)
            .Skip((filter.PageNumber - 1) * filter.PageSize).Take(filter.PageSize)
            .Select(x => new AccountingInventoryItemDTO
            {
                ProductId = x.Id, Title = x.Title, Source = x.Source, ProductType = x.ProductType,
                OutOfStock = x.OutOfStock, IsPublished = x.IsPublished,
                LastModifiedAtUtc = x.UpdatedAt ?? x.CreatedAt
            }).ToListAsync(ct);
        return new(clock.GetUtcNow().UtcDateTime, counts?.Total ?? 0, counts?.Available ?? 0,
            counts?.OutOfStock ?? 0, counts?.Published ?? 0,
            new(items, filter.PageNumber, filter.PageSize, counts?.Total ?? 0));
    }

    private IQueryable<AccountingPaidOrderDTO> PaidOrders(string? currency)
    {
        // Keep financial history even if an order/transaction is later soft deleted.
        // A grouped left join avoids counting retries as additional orders. Never use UpdatedAt:
        // fulfillment, edits and retry handling can change it after the actual payment date.
        var dates = db.PaymentTransactions.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.Status == PaymentTransactionStatus.Succeeded && x.CreatedAt != null)
            .GroupBy(x => x.OrderId).Select(g => new { OrderId = g.Key, PaidAt = g.Min(x => x.CreatedAt) });
        var orders = db.Orders.IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.PaymentStatus == PaymentStatus.Paid);
        if (currency is not null) orders = orders.Where(x => x.Currency.Trim().ToUpper() == currency);
        return from order in orders
            join date in dates on order.Id equals date.OrderId into matches
            from date in matches.DefaultIfEmpty()
            select new AccountingPaidOrderDTO
            {
                Id = order.Id, UserId = order.UserId, OrderNumber = order.OrderNumber, PaidAtUtc = date == null ? null : date.PaidAt,
                Status = order.Status, Currency = order.Currency.Trim().ToUpper(),
                IncludedInSales = order.Status != OrderStatus.Draft && order.Status != OrderStatus.Cancelled
                    && order.Status != OrderStatus.Rejected && order.Status != OrderStatus.Refunded,
                GrossSales = order.Subtotal, Discounts = order.DiscountAmount,
                NetSales = Math.Max(0, order.Subtotal - order.DiscountAmount),
                Tax = order.TaxAmount, DeliveryCharges = order.DeliveryFee, OrderValue = order.TotalAmount
            };
    }

    private Task<int> MissingDatesAsync(string? currency, CancellationToken ct)
        => PaidOrders(currency).CountAsync(x => x.PaidAtUtc == null, ct);

    private static IQueryable<AccountingPaidOrderDTO> InPeriod(IQueryable<AccountingPaidOrderDTO> query, Window window)
        => query.Where(x => x.PaidAtUtc >= window.StartUtc && x.PaidAtUtc < window.EndUtc);

    private static IQueryable<AccountingTotalsDTO> Aggregate(IQueryable<AccountingPaidOrderDTO> query)
        => query.GroupBy(x => x.Currency).Select(g => new AccountingTotalsDTO
        {
            Currency = g.Key, PaidOrders = g.Count(), SalesOrders = g.Count(x => x.IncludedInSales),
            PaidOrderValue = g.Sum(x => x.OrderValue),
            GrossSales = g.Sum(x => x.IncludedInSales ? x.GrossSales : 0),
            Discounts = g.Sum(x => x.IncludedInSales ? x.Discounts : 0),
            NetSales = g.Sum(x => x.IncludedInSales ? x.NetSales : 0),
            Tax = g.Sum(x => x.IncludedInSales ? x.Tax : 0),
            DeliveryCharges = g.Sum(x => x.IncludedInSales ? x.DeliveryCharges : 0),
            SalesOrderValue = g.Sum(x => x.IncludedInSales ? x.OrderValue : 0)
        });

    private static AccountingTotalsDTO Sum(string currency, IEnumerable<AccountingTotalsDTO> values)
    {
        var rows = values.ToList();
        return new()
        {
            Currency = currency, PaidOrders = rows.Sum(x => x.PaidOrders), SalesOrders = rows.Sum(x => x.SalesOrders),
            PaidOrderValue = rows.Sum(x => x.PaidOrderValue), GrossSales = rows.Sum(x => x.GrossSales),
            Discounts = rows.Sum(x => x.Discounts), NetSales = rows.Sum(x => x.NetSales), Tax = rows.Sum(x => x.Tax),
            DeliveryCharges = rows.Sum(x => x.DeliveryCharges), SalesOrderValue = rows.Sum(x => x.SalesOrderValue)
        };
    }

    private Window ResolveWindow(AccountingFilterDTO filter)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime.AddHours(3));
        var to = filter.To ?? today;
        var from = filter.From ?? new DateOnly(to.Year, to.Month, 1);
        if (from.Year < 2009 || to.Year >= 9999 || from > to || to.DayNumber - from.DayNumber >= 366)
            throw new ArgumentException("Use an inclusive date range of at most 366 days, from 2009 through 9998, with From <= To.");
        var currency = string.IsNullOrWhiteSpace(filter.Currency) ? null : filter.Currency.Trim().ToUpperInvariant();
        if (currency is not null && (currency.Length != 3 || currency.Any(c => c < 'A' || c > 'Z')))
            throw new ArgumentException("Currency must be a three-letter currency code, or empty for separate totals per currency.");
        return new(from, to, currency,
            DateTime.SpecifyKind(from.ToDateTime(TimeOnly.MinValue).AddHours(-3), DateTimeKind.Utc),
            DateTime.SpecifyKind(to.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(-3), DateTimeKind.Utc));
    }

    private static void ValidatePaging(int page, int size)
    {
        if (page < 1 || size < 1 || size > 100 || (long)(page - 1) * size > int.MaxValue)
            throw new ArgumentException("PageNumber must be positive and PageSize must be between 1 and 100; the page offset must fit a 32-bit integer.");
    }

    private sealed record Window(DateOnly From, DateOnly To, string? Currency, DateTime StartUtc, DateTime EndUtc)
    {
        public AccountingPeriodDTO Period => new(From, To, Currency);
    }
}
