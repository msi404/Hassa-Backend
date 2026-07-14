using FluentValidation;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.UserManagment;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public sealed class RegionService(
    IRepositoryManger repository,
    IValidator<RegionCreateDTO> createValidator,
    IValidator<RegionUpdateDTO> updateValidator)
    : ServiceBase<Region, RegionDTO, RegionCreateDTO, RegionUpdateDTO, RegionFilterDTO>(
        repository, repository.Region, createValidator, updateValidator), IRegionService
{
    protected override IQueryable<Region> Query(bool trackChanges)
        => Repository.FindAll(trackChanges)
            .Include(r => r.Province);

    protected override IQueryable<Region> ApplyFilter(IQueryable<Region> query, RegionFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);

        if (!string.IsNullOrWhiteSpace(filter.Name))
            query = query.Where(x => x.Name.Contains(filter.Name));
        if (!string.IsNullOrWhiteSpace(filter.NameEn))
            query = query.Where(x => x.NameEn.Contains(filter.NameEn));
        if (!string.IsNullOrWhiteSpace(filter.ImagePath))
            query = query.Where(x => x.ImagePath.Contains(filter.ImagePath));
        if (!string.IsNullOrWhiteSpace(filter.Code))
            query = query.Where(x => x.Code.Contains(filter.Code));
        if (filter.ProvinceId.HasValue)
            query = query.Where(x => x.ProvinceId == filter.ProvinceId.Value);

        return query;
    }
}
