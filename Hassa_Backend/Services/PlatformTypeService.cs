using FluentValidation;
using FluentValidation.Results;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public sealed class PlatformTypeService(
    IUnitOfWork unitOfWork,
    IValidator<PlatformTypeCreateDTO> createValidator,
    IValidator<PlatformTypeUpdateDTO> updateValidator)
    : ServiceBase<PlatformType, PlatformTypeDTO, PlatformTypeCreateDTO, PlatformTypeUpdateDTO, PlatformTypeFilterDTO>(
        unitOfWork, createValidator, updateValidator), IPlatformTypeService
{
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
