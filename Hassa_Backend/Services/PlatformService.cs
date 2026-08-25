using FluentValidation;
using FluentValidation.Results;
using Hassa_Backend.Extensions;
using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;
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
        if (filter.PlatformTypeId.HasValue)
            query = query.Where(x => x.PlatformTypeId == filter.PlatformTypeId.Value);
        if (filter.PlatformCategory.HasValue)
            query = query.Where(x => x.PlatformCategory == filter.PlatformCategory.Value);

        return query;
    }

    public override async Task<PlatformDTO> Create(PlatformCreateDTO dto)
    {
        await ValidateRelationshipsAsync(dto.PlatformParantId, dto.PlatformTypeId, dto.PlatformCategory);
        return await base.Create(dto);
    }

    public override async Task<PlatformDTO?> Update(Guid id, PlatformUpdateDTO dto)
    {
        await ValidateRelationshipsAsync(dto.PlatformParantId, dto.PlatformTypeId, dto.PlatformCategory, id);
        return await base.Update(id, dto);
    }


    public async Task<BaseResponse<PagedList<PlatformDTO>>> GetParantPlatform(PlatformFilterDTO filter)
    {
        var query = ApplyFilter(Repository.FindByCondition(p => p.PlatformParantId == null, false), filter);
        query = ApplySearch(query, filter.Search);

        var platforms = await query.Select(p => new PlatformDTO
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
            PlatformTypeId = p.PlatformTypeId,
            PlatformCategory = p.PlatformCategory,
            PlatformType = p.PlatformType == null ? null : new PlatformTypeSimplifiedDTO
            {
                Id = p.PlatformType.Id,
                Name = p.PlatformType.Name,
                NameEn = p.PlatformType.NameEn,
                ImagePath = p.PlatformType.ImagePath
            }

        })
            .Paginate(filter);

        return BaseResponse<PagedList<PlatformDTO>>.Success(platforms);
    }

    public async Task<BaseResponse<PagedList<PlatformDTO>>> GetLeafPlatform(PlatformFilterDTO filter)
    {
        var query = ApplyFilter(Repository.FindByCondition(p => p.PlatformParantId != null, false), filter);
        query = ApplySearch(query, filter.Search);

        var platforms = await query.Select(p => new PlatformDTO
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
                PlatformTypeId = p.PlatformTypeId,
                PlatformCategory = p.PlatformCategory,
                PlatformType = p.PlatformType == null ? null : new PlatformTypeSimplifiedDTO
                {
                    Id = p.PlatformType.Id,
                    Name = p.PlatformType.Name,
                    NameEn = p.PlatformType.NameEn,
                    ImagePath = p.PlatformType.ImagePath
                }

            })
            .Paginate(filter);

        return BaseResponse<PagedList<PlatformDTO>>.Success(platforms);
    }
    

    private async Task ValidateRelationshipsAsync(
        Guid? parentId,
        Guid? platformTypeId,
        PlatformCategory? platformCategory,
        Guid? platformId = null)
    {
        var failures = new List<ValidationFailure>();

        if (!parentId.HasValue && platformCategory.HasValue)
            failures.Add(new ValidationFailure(
                nameof(PlatformCreateDTO.PlatformCategory),
                "Root platforms cannot have a platform category; it only applies to child platforms."));

        if (parentId.HasValue)
        {
            var parentExists = await UnitOfWork.Platform
                .FindByCondition(platform => platform.Id == parentId.Value, trackChanges: false)
                .AnyAsync();
            if (!parentExists)
                failures.Add(new ValidationFailure(nameof(PlatformCreateDTO.PlatformParantId), "Parent platform not found."));

            if (platformId.HasValue && parentId.Value == platformId.Value)
                failures.Add(new ValidationFailure(nameof(PlatformCreateDTO.PlatformParantId), "A platform cannot be its own parent."));

            if (platformTypeId.HasValue)
                failures.Add(new ValidationFailure(
                    nameof(PlatformCreateDTO.PlatformTypeId),
                    "Only root platforms can be assigned directly to a platform type."));

            if (platformId.HasValue && parentExists && await WouldCreateCycleAsync(platformId.Value, parentId.Value))
                failures.Add(new ValidationFailure(nameof(PlatformCreateDTO.PlatformParantId), "The selected parent would create a platform hierarchy cycle."));
        }

        if (platformTypeId.HasValue)
        {
            var typeExists = await UnitOfWork.PlatformType
                .FindByCondition(type => type.Id == platformTypeId.Value, trackChanges: false)
                .AnyAsync();
            if (!typeExists)
                failures.Add(new ValidationFailure(nameof(PlatformCreateDTO.PlatformTypeId), "Platform type not found."));
        }

        if (failures.Count > 0)
            throw new ValidationException(failures);
    }

    private async Task<bool> WouldCreateCycleAsync(Guid platformId, Guid proposedParentId)
    {
        Guid? ancestorId = proposedParentId;
        var visited = new HashSet<Guid>();

        while (ancestorId.HasValue && visited.Add(ancestorId.Value))
        {
            if (ancestorId.Value == platformId)
                return true;

            ancestorId = await UnitOfWork.Platform
                .FindByCondition(platform => platform.Id == ancestorId.Value, trackChanges: false)
                .Select(platform => platform.PlatformParantId)
                .FirstOrDefaultAsync();
        }

        return false;
    }
}
