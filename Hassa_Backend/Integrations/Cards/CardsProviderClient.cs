using Hassa_Backend.Services;

namespace Hassa_Backend.Integrations.Cards;

public sealed class CardsProviderClient(ICardsService cardsService) : IProviderClient
{
    public const string Code = "CARDS";

    public string ServiceCode => Code;

    public Task<ProviderQuote> GetQuoteAsync(ProviderQuoteRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Quantity <= 0)
            return Task.FromResult(new ProviderQuote(false, request.Name, 0, 0, 0, request.Currency, "Quantity must be greater than zero."));

        var quote = new ProviderQuote(
            true,
            request.Name,
            request.UnitPrice,
            request.DiscountAmount,
            request.TaxAmount,
            request.Currency);

        return Task.FromResult(quote);
    }

    public async Task<ProviderFulfillmentResult> FulfillAsync(ProviderFulfillmentRequest request, CancellationToken cancellationToken = default)
    {
        var items = new List<ProviderFulfilledItem>();

        for (var index = 0; index < request.Quantity; index++)
        {
            var hold = await cardsService.HoldCardAsync(request.ExternalItemId, cancellationToken);
            if (!hold.IsSuccess || string.IsNullOrWhiteSpace(hold.HoldId))
                return new ProviderFulfillmentResult(false, items, $"Hold failed for item {request.ExternalItemId}: {hold.RawJson}");

            var purchase = await cardsService.PurchaseCardAsync(hold.HoldId, cancellationToken);
            if (!purchase.IsSuccess || string.IsNullOrWhiteSpace(purchase.CardCode))
                return new ProviderFulfillmentResult(false, items, $"Purchase failed for hold {hold.HoldId}: {purchase.RawJson}");

            items.Add(new ProviderFulfilledItem(
                request.ExternalItemId,
                purchase.CardCode,
                purchase.HoldId ?? hold.HoldId,
                purchase.CardStatus ?? "delivered"));
        }

        return new ProviderFulfillmentResult(true, items);
    }
}
