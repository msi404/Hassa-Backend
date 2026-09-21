namespace Hassa_Backend.Models.DTOs.Dashboard;

public sealed record DashboardCurrencyValueDTO(string Currency, decimal TotalAmount);
public sealed record DashboardOrderTrendDTO(DateOnly Date, int OrdersCount);

public sealed record DashboardSummaryDTO(
    DateTime GeneratedAtUtc,
    int OrdersCount,
    IReadOnlyList<DashboardCurrencyValueDTO> PaidOrderValueByCurrency,
    int ProductsCount,
    int DeliveriesCount,
    IReadOnlyList<DashboardOrderTrendDTO> OrdersTrend);
