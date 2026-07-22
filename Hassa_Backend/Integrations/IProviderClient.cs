namespace Hassa_Backend.Integrations;

public interface IProviderClient
{
    string ServiceCode { get; }

    Task<ProviderQuote> GetQuoteAsync(ProviderQuoteRequest request, CancellationToken cancellationToken = default);

    Task<ProviderFulfillmentResult> FulfillAsync(ProviderFulfillmentRequest request, CancellationToken cancellationToken = default);
}
