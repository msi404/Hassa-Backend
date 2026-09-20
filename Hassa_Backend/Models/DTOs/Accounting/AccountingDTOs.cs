using Hassa_Backend.Helpers;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Accounting;

public enum AccountingGranularity { Daily, Monthly }

public class AccountingFilterDTO
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? Currency { get; set; } = "IQD";
}

public sealed class AccountingSalesFilterDTO : AccountingFilterDTO
{
    public AccountingGranularity Granularity { get; set; } = AccountingGranularity.Daily;
}

public sealed class AccountingPaidOrdersFilterDTO : AccountingFilterDTO
{
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public sealed class AccountingInventoryFilterDTO
{
    public ProductSource? Source { get; set; }
    public ProductType? ProductType { get; set; }
    public bool? OutOfStock { get; set; }
    public bool? IsPublished { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public sealed record AccountingPeriodDTO(DateOnly From, DateOnly To, string? Currency)
{
    public string TimeZone => "UTC+03:00 (Baghdad)";
    public string DateBasis => "First recorded successful payment transaction per order";
}

public sealed class AccountingTotalsDTO
{
    public string Currency { get; set; } = string.Empty;
    public int PaidOrders { get; set; }
    public int SalesOrders { get; set; }
    public int ExcludedPaidOrders => PaidOrders - SalesOrders;
    public decimal PaidOrderValue { get; set; }
    public decimal GrossSales { get; set; }
    public decimal Discounts { get; set; }
    public decimal NetSales { get; set; }
    public decimal Tax { get; set; }
    public decimal DeliveryCharges { get; set; }
    public decimal SalesOrderValue { get; set; }
    public decimal AverageSalesOrderValue => SalesOrders == 0 ? 0 : SalesOrderValue / SalesOrders;
    public decimal? CostOfGoodsSold => null;
    public decimal? GrossProfit => null;
    public decimal? GrossMarginPercent => null;
    public bool GrossProfitAvailable => false;
    public string GrossProfitUnavailableReason =>
        "Historical purchase costs and any required currency conversion rates are not recorded for sold items.";
}

public sealed record AccountingSummaryDTO(
    AccountingPeriodDTO Period, DateTime GeneratedAtUtc, List<AccountingTotalsDTO> Totals,
    int PaidOrdersWithoutPaymentDate, IReadOnlyList<string> Notes);

public sealed record AccountingSalesBucketDTO(DateOnly PeriodStart, AccountingTotalsDTO Totals);

public sealed record AccountingSalesDTO(
    AccountingPeriodDTO Period, AccountingGranularity Granularity, DateTime GeneratedAtUtc,
    List<AccountingSalesBucketDTO> Buckets, int PaidOrdersWithoutPaymentDate, IReadOnlyList<string> Notes);

public sealed class AccountingPaidOrderDTO
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public DashboardCustomerDTO? Customer { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public DateTime? PaidAtUtc { get; set; }
    public OrderStatus Status { get; set; }
    public string Currency { get; set; } = string.Empty;
    public bool IncludedInSales { get; set; }
    public decimal GrossSales { get; set; }
    public decimal Discounts { get; set; }
    public decimal NetSales { get; set; }
    public decimal Tax { get; set; }
    public decimal DeliveryCharges { get; set; }
    public decimal OrderValue { get; set; }
}

public sealed record AccountingPaidOrdersDTO(
    AccountingPeriodDTO Period, DateTime GeneratedAtUtc, PagedList<AccountingPaidOrderDTO> Orders,
    int PaidOrdersWithoutPaymentDate, IReadOnlyList<string> Notes);

public sealed class AccountingInventoryItemDTO
{
    public Guid ProductId { get; set; }
    public string Title { get; set; } = string.Empty;
    public ProductSource Source { get; set; }
    public ProductType ProductType { get; set; }
    public bool OutOfStock { get; set; }
    public bool IsPublished { get; set; }
    public DateTime? LastModifiedAtUtc { get; set; }
    public int? QuantityOnHand => null;
    public int? CountedQuantity => null;
    public int? StocktakeVariance => null;
}

public sealed record AccountingInventoryDTO(
    DateTime GeneratedAtUtc, int ProductCount, int AvailableProductCount, int OutOfStockProductCount,
    int PublishedProductCount, PagedList<AccountingInventoryItemDTO> Products)
{
    public string InventoryBasis => "Current catalog product availability; counts represent products, not units";
    public bool StocktakingAvailable => false;
    public string StocktakingUnavailableReason =>
        "Stock quantities, stock movements and physical count records are not stored. Supplier availability cannot determine stocktake variances.";
}
