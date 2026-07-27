using FluentValidation;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public sealed class BrandService(
    IUnitOfWork unitOfWork,
    IValidator<BrandCreateDTO> createValidator,
    IValidator<BrandUpdateDTO> updateValidator)
    : ServiceBase<Brand, BrandDTO, BrandCreateDTO, BrandUpdateDTO, BrandFilterDTO>(
        unitOfWork, createValidator, updateValidator), IBrandService
{
    protected override IQueryable<Brand> Query(bool trackChanges)
        => Repository.FindAll(trackChanges)
            .Include(b => b.Products);

    protected override IQueryable<Brand> ApplyFilter(IQueryable<Brand> query, BrandFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);

        if (!string.IsNullOrWhiteSpace(filter.Title))
            query = query.Where(x => x.Title.Contains(filter.Title));
        if (!string.IsNullOrWhiteSpace(filter.TitleEn))
            query = query.Where(x => x.TitleEn.Contains(filter.TitleEn));

        return query;
    }
}
