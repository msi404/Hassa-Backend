using Hassa_Backend.Models.LikeCard;

namespace Hassa_Backend.Services.LikeCard;

public sealed record LikeCardOrderItemRequest(int ProductId, int Quantity, string StoreProductId);

public interface ILikeCardService
{
    Task<LikeCardBalanceResult> GetBalanceAsync(CancellationToken cancellationToken = default);
    Task<List<LikeCardProduct>> GetCategoriesAsync(CancellationToken cancellationToken = default);
    Task<List<LikeCardProduct>> GetProductsAsync(IEnumerable<int> productIds, CancellationToken cancellationToken = default);
    Task<List<LikeCardProduct>> GetProductsByCategoryAsync(int categoryId, CancellationToken cancellationToken = default);
    Task<LikeCardBulkOrderResult> CreateBulkOrderAsync(string referenceId, IEnumerable<LikeCardOrderItemRequest> items, CancellationToken cancellationToken = default);
    Task<LikeCardBulkOrderDetailsResult> GetBulkOrderAsync(string bulkOrderId, CancellationToken cancellationToken = default);
    string DecryptSerial(string encryptedSerial);
}
