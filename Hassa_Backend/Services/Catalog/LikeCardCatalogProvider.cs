using Hassa_Backend.Models.Catalog;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.LikeCard;

namespace Hassa_Backend.Services.Catalog;

public sealed class LikeCardCatalogProvider(ILikeCardService likeCardService, ILogger<LikeCardCatalogProvider> logger) : ICatalogProviderClient
{
    public ProductSource Source => ProductSource.LikeCard;

    public async Task<ExternalProductSnapshot> GetProductAsync(int externalProductId, CancellationToken cancellationToken = default)
    {
        try
        {
            var products = await likeCardService.GetProductsAsync([externalProductId], cancellationToken);
            var product = products.FirstOrDefault(p => p.ProductId == externalProductId);

            if (product is null)
                return ExternalProductSnapshot.NotFound();

            return new ExternalProductSnapshot
            {
                Found = true,
                Name = string.IsNullOrWhiteSpace(product.Name) ? null : product.Name,
                ImageUrl = product.ImageUrl,
                ReferencePrice = product.Price,
                OutOfStock = !product.Available
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to fetch LikeCard product {ProductId}", externalProductId);
            return ExternalProductSnapshot.NotFound();
        }
    }
}
