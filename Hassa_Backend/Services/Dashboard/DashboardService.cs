using Hassa_Backend.Data;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.DTOs.Dashboard;
using Hassa_Backend.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services.Dashboard;

public sealed class DashboardService(AppData db, TimeProvider clock)
{
    public async Task<DashboardSummaryDTO> GetSummaryAsync(OrderSelectionFilterDTO filter, CancellationToken ct = default)
    {
        var query = OrderSelection.Apply(db.Orders.AsNoTracking(), filter);
        var now = clock.GetUtcNow();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, OrderSelection.Baghdad).DateTime);
        var trendTo = filter.To ?? (filter.From > today ? filter.From.Value : today);
        var trendFrom = filter.From ?? DateOnly.FromDayNumber(Math.Max(1, trendTo.DayNumber - 6));

        var ordersCount = await query.CountAsync(ct);
        var paid = await query.Where(o => o.PaymentStatus == PaymentStatus.Paid)
            .GroupBy(o => o.Currency)
            .OrderBy(g => g.Key)
            .Select(g => new DashboardCurrencyValueDTO(g.Key, g.Sum(o => o.TotalAmount)))
            .ToListAsync(ct);
        var productsCount = await query.SelectMany(o => o.OrderItems)
            .Where(i => !i.IsDeleted).Select(i => i.ProductId).Distinct().CountAsync(ct);
        var deliveriesCount = await query.Where(o => o.Delivery != null && !o.Delivery.IsDeleted)
            .Select(o => o.DeliveryId).Distinct().CountAsync(ct);

        var startUtc = OrderSelection.StartUtc(trendFrom);
        var endUtc = OrderSelection.StartUtc(trendTo.AddDays(1));
        var trendQuery = query.Where(o => o.CreatedAt >= startUtc && o.CreatedAt < endUtc);
        // Npgsql translates this to AT TIME ZONE before grouping, independently of session timezone.
        var groups = trendQuery.GroupBy(o => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(
            o.CreatedAt!.Value, "Asia/Baghdad").Date);
        var daily = await groups.Select(g => new { Date = g.Key, Count = g.Count() }).ToListAsync(ct);
        var counts = daily.ToDictionary(x => DateOnly.FromDateTime(x.Date), x => x.Count);
        var trend = Enumerable.Range(trendFrom.DayNumber, trendTo.DayNumber - trendFrom.DayNumber + 1)
            .Select(day => DateOnly.FromDayNumber(day))
            .Select(day => new DashboardOrderTrendDTO(day, counts.GetValueOrDefault(day))).ToList();

        return new(now.UtcDateTime, ordersCount, paid, productsCount, deliveriesCount, trend);
    }
}
