using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Services.Interfaces;

public interface IPromotionService : IServiceBase<PromotionDTO, PromotionCreateDTO, PromotionUpdateDTO, PromotionFilterDTO>
{
    Task<PagedList<PromotionContextDTO>> GetContextsAsync(
        PromotionContextFilterDTO filter,
        CancellationToken cancellationToken = default);
    Task<PromotionContextDTO?> GetContextByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PromotionContextDTO?> GetContextByPromotionIdAsync(Guid promotionId, CancellationToken cancellationToken = default);

    Task<PromotionEvaluation> EvaluateAsync(
        string promoCode,
        Guid userId,
        string? phoneNumber,
        IReadOnlyCollection<OrderItem> orderItems,
        CancellationToken cancellationToken = default);

    /// Resolves a promo code to its promotion id without evaluating eligibility - used to obtain
    /// an advisory-lock key before EvaluateAsync runs, so usage-limit checks can be serialized
    /// per promotion across concurrent checkouts. Returns null if the code doesn't exist.
    Task<Guid?> FindPromotionIdByCodeAsync(string promoCode, CancellationToken cancellationToken = default);
}

public sealed record PromotionEvaluation(Guid PromotionId, string PromoCode, decimal DiscountAmount,decimal Amount ,DiscountType DiscountType);
