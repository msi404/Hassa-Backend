using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Integrations;

public sealed record ProviderQuoteRequest(
    string ServiceCode,
    ItemType ItemType,
    string ExternalItemId,
    string Name,
    int Quantity,
    decimal UnitPrice,
    decimal DiscountAmount,
    decimal TaxAmount,
    string Currency);

public sealed record ProviderQuote(
    bool IsSuccess,
    string Name,
    decimal UnitPrice,
    decimal DiscountAmount,
    decimal TaxAmount,
    string Currency,
    string? Error = null);

public sealed record ProviderFulfillmentRequest(
    string ServiceCode,
    string ExternalItemId,
    int Quantity);

public sealed record ProviderFulfilledItem(
    string ExternalItemId,
    string Code,
    string? Reference,
    string Status);

public sealed record ProviderFulfillmentResult(
    bool IsSuccess,
    IReadOnlyList<ProviderFulfilledItem> Items,
    string? Error = null);
