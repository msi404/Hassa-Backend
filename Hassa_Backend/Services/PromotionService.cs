using FluentValidation;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Services;

public sealed class PromotionService(
    IRepositoryManger repository,
    IValidator<PromotionCreateDTO> createValidator,
    IValidator<PromotionUpdateDTO> updateValidator)
    : ServiceBase<Promotion, PromotionDTO, PromotionCreateDTO, PromotionUpdateDTO, PromotionFilterDTO>(
        repository, repository.Promotion, createValidator, updateValidator), IPromotionService
{
    protected override IQueryable<Promotion> ApplyFilter(IQueryable<Promotion> query, PromotionFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);

        if (!string.IsNullOrWhiteSpace(filter.PromoCode))
            query = query.Where(x => x.PromoCode.Contains(filter.PromoCode));
        if (filter.DiscountType.HasValue)
            query = query.Where(x => x.DiscountType == filter.DiscountType.Value);
        if (filter.DiscountAmount.HasValue)
            query = query.Where(x => x.DiscountAmount == filter.DiscountAmount.Value);

        return query;
    }
}
