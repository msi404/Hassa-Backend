using FluentValidation;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.UserManagment;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public sealed class ProvinceService(
    IRepositoryManger repository,
    IValidator<ProvinceCreateDTO> createValidator,
    IValidator<ProvinceUpdateDTO> updateValidator)
    : ServiceBase<Province, ProvinceDTO, ProvinceCreateDTO, ProvinceUpdateDTO, ProvinceFilterDTO>(
        repository, repository.Province, createValidator, updateValidator), IProvinceService
{
    protected override IQueryable<Province> Query(bool trackChanges)
        => Repository.FindAll(trackChanges)
            .Include(p => p.Regions);

    protected override IQueryable<Province> ApplyFilter(IQueryable<Province> query, ProvinceFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);

        if (!string.IsNullOrWhiteSpace(filter.Name))
            query = query.Where(x => x.Name.Contains(filter.Name));

        return query;
    }
}
