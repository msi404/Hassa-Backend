using FluentValidation;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Services;

public sealed class BannerService(
    IUnitOfWork unitOfWork,
    IValidator<BannerCreateDTO> createValidator,
    IValidator<BannerUpdateDTO> updateValidator)
    : ServiceBase<Banner, BannerDTO, BannerCreateDTO, BannerUpdateDTO, BannerFilterDTO>(
        unitOfWork, createValidator, updateValidator), IBannerService
{
    protected override IQueryable<Banner> ApplyFilter(IQueryable<Banner> query, BannerFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);

        if (!string.IsNullOrWhiteSpace(filter.Title))
            query = query.Where(banner => banner.Title.Contains(filter.Title));
        if (!string.IsNullOrWhiteSpace(filter.TitleEn))
            query = query.Where(banner => banner.TitleEn.Contains(filter.TitleEn));
        if (filter.Location.HasValue)
            query = query.Where(banner => banner.Location == filter.Location.Value);

        return query;
    }
}
