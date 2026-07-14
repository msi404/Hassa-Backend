using FluentValidation;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Services.Interfaces;

namespace Hassa_Backend.Services;

public sealed class PlatformService(
    IRepositoryManger repository,
    IValidator<PlatformCreateDTO> createValidator,
    IValidator<PlatformUpdateDTO> updateValidator)
    : ServiceBase<Platform, PlatformDTO, PlatformCreateDTO, PlatformUpdateDTO, PlatformFilterDTO>(
        repository, repository.Platform, createValidator, updateValidator), IPlatformService
{
    protected override IQueryable<Platform> ApplyFilter(IQueryable<Platform> query, PlatformFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);

        if (!string.IsNullOrWhiteSpace(filter.Name))
            query = query.Where(x => x.Name.Contains(filter.Name));
        if (!string.IsNullOrWhiteSpace(filter.NameEn))
            query = query.Where(x => x.NameEn.Contains(filter.NameEn));
        if (!string.IsNullOrWhiteSpace(filter.ImagePath))
            query = query.Where(x => x.ImagePath.Contains(filter.ImagePath));

        return query;
    }
}
