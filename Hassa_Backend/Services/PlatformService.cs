using FluentValidation;
using Hassa_Backend.Extensions;
using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public sealed class PlatformService(
    IUnitOfWork unitOfWork,
    IValidator<PlatformCreateDTO> createValidator,
    IValidator<PlatformUpdateDTO> updateValidator)
    : ServiceBase<Platform, PlatformDTO, PlatformCreateDTO, PlatformUpdateDTO, PlatformFilterDTO>(
        unitOfWork, createValidator, updateValidator), IPlatformService
{
    protected override IQueryable<Platform> Query(bool trackChanges)
        => Repository.FindAll(trackChanges)
            .Include(p => p.Products)
            .Include(p => p.PlatformParant);

    protected override IQueryable<Platform> ApplyFilter(IQueryable<Platform> query, PlatformFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);

        if (!string.IsNullOrWhiteSpace(filter.Name))
            query = query.Where(x => x.Name.Contains(filter.Name));
        if (!string.IsNullOrWhiteSpace(filter.NameEn))
            query = query.Where(x => x.NameEn.Contains(filter.NameEn));
        if (!string.IsNullOrWhiteSpace(filter.PlatformApiId))
            query = query.Where(x => x.PlatformApiId == filter.PlatformApiId);
        if (filter.PlatformParantId.HasValue)
            query = query.Where(x => x.PlatformParantId == filter.PlatformParantId.Value);

        return query;
    }


    public async Task<BaseResponse<PagedList<PlatformDTO>>> GetParantPlatform(BaseFilter filter)
    {
        var platforms = await Repository.FindByCondition(p => p.PlatformParantId == null, true).Select(p => new PlatformDTO
        {
            Id = p.Id,
            Name = p.Name,
            NameEn = p.NameEn,
            Color1 = p.Color1,
            Color2 = p.Color2,
            CreatedAt = p.CreatedAt,
            PlatformApiId = p.PlatformApiId,
            UpdatedAt = p.UpdatedAt,
            ImagePath = p.ImagePath,

        })
            .Paginate(filter);

        return BaseResponse<PagedList<PlatformDTO>>.Success(platforms);
    }
}
