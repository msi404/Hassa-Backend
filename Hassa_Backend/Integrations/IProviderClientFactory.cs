namespace Hassa_Backend.Integrations;

public interface IProviderClientFactory
{
    IProviderClient Resolve(string serviceCode);
}
