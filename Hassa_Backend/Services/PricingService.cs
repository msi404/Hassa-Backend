using FluentValidation;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Services;

public sealed class PricingService(
    IRepositoryManger repository,
    IValidator<PricingCreateDTO> createValidator,
    IValidator<PricingUpdateDTO> updateValidator)
    : ServiceBase<Pricing, PricingDTO, PricingCreateDTO, PricingUpdateDTO, PricingFilterDTO>(
        repository, repository.Pricing, createValidator, updateValidator), IPricingService
{
    protected override IQueryable<Pricing> ApplyFilter(IQueryable<Pricing> query, PricingFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);

        if (filter.TotalPrice.HasValue)
            query = query.Where(x => x.TotalPrice == filter.TotalPrice.Value);
        if (filter.SubTotal.HasValue)
            query = query.Where(x => x.SubTotal == filter.SubTotal.Value);
        if (filter.ShippingCost.HasValue)
            query = query.Where(x => x.ShippingCost == filter.ShippingCost.Value);
        if (filter.DiscountAmount.HasValue)
            query = query.Where(x => x.DiscountAmount == filter.DiscountAmount.Value);

        return query;
    }
}
