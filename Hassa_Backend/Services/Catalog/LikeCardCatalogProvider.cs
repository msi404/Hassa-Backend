using Hassa_Backend.Models.Catalog;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.LikeCard;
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

    public async Task<List<CatalogProductListItemDTO>> ListProductsAsync(int? categoryId, CancellationToken cancellationToken = default)
    {
        try
        {
            // No categoryId => "get it all": walks every leaf category. LikeCard has no native
            // list-everything endpoint, so this fans out one request per leaf (see
            // LikeCardService.GetAllProductsAsync) - slow on a cold cache, cached after that.
            var products = categoryId is null
                ? await likeCardService.GetAllProductsAsync(cancellationToken)
                : await likeCardService.GetProductsByCategoryAsync(categoryId.Value, cancellationToken);

            return products.Select(ToListItem).ToList();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to list LikeCard products (categoryId={CategoryId})", categoryId);
            return [];
        }
    }

    private static CatalogProductListItemDTO ToListItem(LikeCardProduct product) => new()
    {
        ExternalId = product.ProductId,
        Name = product.Name,
        Available = product.Available,
        Price = product.Price,
        ImageUrl = product.ImageUrl
    };
}
