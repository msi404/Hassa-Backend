using FluentValidation;
using FluentValidation.Results;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Services.Interfaces;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public sealed class PlatformTypeService(
    IUnitOfWork unitOfWork,
    IValidator<PlatformTypeCreateDTO> createValidator,
    IValidator<PlatformTypeUpdateDTO> updateValidator)
    : ServiceBase<PlatformType, PlatformTypeDTO, PlatformTypeCreateDTO, PlatformTypeUpdateDTO, PlatformTypeFilterDTO>(
        unitOfWork, createValidator, updateValidator), IPlatformTypeService
{
    protected override IQueryable<PlatformType> ApplySort(
        IQueryable<PlatformType> query,
        PlatformTypeFilterDTO filter)
    {
        if (!string.IsNullOrWhiteSpace(filter.SortBy) &&
            !string.Equals(filter.SortBy, nameof(PlatformType.OrderIndex), StringComparison.OrdinalIgnoreCase))
            return base.ApplySort(query, filter);

        var ordered = string.Equals(filter.SortDir, "desc", StringComparison.OrdinalIgnoreCase)
            ? query.OrderByDescending(type => type.OrderIndex)
            : query.OrderBy(type => type.OrderIndex);

        // Duplicate positions are allowed; a stable tie-breaker keeps pagination consistent.
        return ordered.ThenBy(type => type.Id);
    }

    public override async Task<PlatformTypeDTO?> Update(Guid id, PlatformTypeUpdateDTO dto)
    {
        await updateValidator.ValidateAndThrowAsync(dto);
        var entity = await Repository.FindByCondition(type => type.Id == id, trackChanges: true)
            .FirstOrDefaultAsync();
        if (entity is null) return null;

        entity.Name = dto.Name;
        entity.NameEn = dto.NameEn;
        entity.ImagePath = dto.ImagePath;
        if (dto.OrderIndex.HasValue)
            entity.OrderIndex = dto.OrderIndex.Value;
        entity.UpdatedAt = DateTime.UtcNow;

        await UnitOfWork.ExecuteInTransactionAsync(_ =>
        {
            Repository.Update(entity);
            return Task.CompletedTask;
        });
        return entity.Adapt<PlatformTypeDTO>();
    }

    protected override IQueryable<PlatformType> ApplyFilter(
        IQueryable<PlatformType> query,
        PlatformTypeFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);

        if (!string.IsNullOrWhiteSpace(filter.Name))
            query = query.Where(type => type.Name.Contains(filter.Name));
        if (!string.IsNullOrWhiteSpace(filter.NameEn))
            query = query.Where(type => type.NameEn.Contains(filter.NameEn));

        return query;
    }

    public override async Task<bool> Delete(Guid id)
    {
        var isInUse = await UnitOfWork.Platform
            .FindByCondition(platform => platform.PlatformTypeId == id, trackChanges: false)
            .AnyAsync();

        if (isInUse)
        {
            throw new ValidationException([
                new ValidationFailure(nameof(id), "Platform type cannot be deleted while platforms are assigned to it.")
            ]);
        }

        return await base.Delete(id);
    }
}
