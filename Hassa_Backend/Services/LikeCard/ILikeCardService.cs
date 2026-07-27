using Hassa_Backend.Models.LikeCard;

namespace Hassa_Backend.Services.LikeCard;

public sealed record LikeCardOrderItemRequest(int ProductId, int Quantity, string StoreProductId);

public interface ILikeCardService
{
    Task<LikeCardBalanceResult> GetBalanceAsync(CancellationToken cancellationToken = default);

    /// <summary>Full category tree, root categories with nested <see cref="LikeCardCategory.Children"/>.</summary>
    Task<List<LikeCardCategory>> GetCategoriesAsync(CancellationToken cancellationToken = default);

    Task<List<LikeCardProduct>> GetProductsAsync(IEnumerable<int> productIds, CancellationToken cancellationToken = default);
    Task<List<LikeCardProduct>> GetProductsByCategoryAsync(int categoryId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Walks the whole category tree and fetches products for every leaf category. LikeCard has no
    /// native "list everything" endpoint, so this issues one request per leaf (bounded concurrency)
    /// and caches the result briefly - expect this to take real time on a cold cache.
    /// </summary>
    Task<List<LikeCardProduct>> GetAllProductsAsync(CancellationToken cancellationToken = default);
    Task<LikeCardBulkOrderResult> CreateBulkOrderAsync(string referenceId, IEnumerable<LikeCardOrderItemRequest> items, CancellationToken cancellationToken = default);
    Task<LikeCardBulkOrderDetailsResult> GetBulkOrderAsync(string bulkOrderId, CancellationToken cancellationToken = default);
    string DecryptSerial(string encryptedSerial);
}
