using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Helpers;

namespace Hassa_Backend.Services.Interfaces;

public interface IPromotionService : IServiceBase<PromotionDTO, PromotionCreateDTO, PromotionUpdateDTO, PromotionFilterDTO>
{
    Task<PagedList<PromotionContextDTO>> GetContextsAsync(
        PromotionContextFilterDTO filter,
        CancellationToken cancellationToken = default);
    Task<PromotionContextDTO?> GetContextByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PromotionContextDTO?> GetContextByPromotionIdAsync(Guid promotionId, CancellationToken cancellationToken = default);

    Task<PromotionEvaluation> EvaluateAsync(
        Guid? promotionId,
        string? promoCode,
        Guid userId,
        string? phoneNumber,
        IReadOnlyCollection<OrderItem> orderItems,
        CancellationToken cancellationToken = default);
}

public sealed record PromotionEvaluation(Guid PromotionId, string PromoCode, decimal DiscountAmount);
