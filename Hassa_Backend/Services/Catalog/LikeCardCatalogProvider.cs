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
            logger.LogWarning(
                ex,
                "Could not refresh LikeCard product {ProductId}: {Reason}",
                externalProductId,
                ex.Message);
            // A provider/authentication/transport failure is not evidence that a product is
            // missing. Let callers return a provider error and leave the cached stock state
            // unchanged instead of incorrectly converting the failure into OutOfStock=true.
            throw;
        }
    }

    public async Task<List<CatalogProductListItemDTO>> ListProductsAsync(int? categoryId, CancellationToken cancellationToken = default)
    {
        // No categoryId => "get it all": walks every leaf category. LikeCard has no native
        // list-everything endpoint, so this fans out one request per leaf (see
        // LikeCardService.GetAllProductsAsync) - slow on a cold cache, cached after that.
        var products = categoryId is null
            ? await likeCardService.GetAllProductsAsync(cancellationToken)
            : await likeCardService.GetProductsByCategoryAsync(categoryId.Value, cancellationToken);

        return products.Select(ToListItem).ToList();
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
