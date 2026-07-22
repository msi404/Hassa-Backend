namespace Hassa_Backend.Integrations;

public sealed class ProviderClientFactory : IProviderClientFactory
{
    private readonly IReadOnlyDictionary<string, IProviderClient> _clients;

    public ProviderClientFactory(IEnumerable<IProviderClient> clients)
    {
        _clients = clients.ToDictionary(c => c.ServiceCode, StringComparer.OrdinalIgnoreCase);
    }

    public IProviderClient Resolve(string serviceCode)
    {
        if (string.IsNullOrWhiteSpace(serviceCode) || !_clients.TryGetValue(serviceCode, out var client))
            throw new InvalidOperationException($"No provider client is registered for service code '{serviceCode}'.");

        return client;
    }
}
