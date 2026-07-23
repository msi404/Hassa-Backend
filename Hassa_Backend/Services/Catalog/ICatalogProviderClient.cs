using Hassa_Backend.Models.Catalog;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Services.Catalog;

public interface ICatalogProviderClient
{
    ProductSource Source { get; }

    Task<ExternalProductSnapshot> GetProductAsync(int externalProductId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Browse this provider's catalog so the dashboard can pick a product to create locally.
    /// <paramref name="categoryId"/> is required for LikeCard (it has no "list everything" endpoint)
    /// and ignored by Nojoom (which only exposes one flat list).
    /// </summary>
    Task<List<CatalogProductListItemDTO>> ListProductsAsync(int? categoryId, CancellationToken cancellationToken = default);
}

public interface ICatalogProviderFactory
{
    ICatalogProviderClient Resolve(ProductSource source);
}

public sealed class CatalogProviderFactory(IEnumerable<ICatalogProviderClient> clients) : ICatalogProviderFactory
{
    public ICatalogProviderClient Resolve(ProductSource source)
    {
        var client = clients.FirstOrDefault(c => c.Source == source);
        return client ?? throw new InvalidOperationException($"No catalog provider is registered for source '{source}'.");
    }
}
