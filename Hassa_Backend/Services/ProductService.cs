using FluentValidation;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public sealed class ProductService(
    IRepositoryManger repository,
    IValidator<ProductCreateDTO> createValidator,
    IValidator<ProductUpdateDTO> updateValidator)
    : ServiceBase<Product, ProductDTO, ProductCreateDTO, ProductUpdateDTO, ProductFilterDTO>(
        repository, repository.Product, createValidator, updateValidator), IProductService
{
    protected override IQueryable<Product> Query(bool trackChanges)
        => Repository.FindAll(trackChanges)
            .Include(p => p.Pricing)
            .Include(p => p.Brand)
            .Include(p => p.Platform)
            .Include(p => p.CardsRegion);

    protected override IQueryable<Product> ApplyFilter(IQueryable<Product> query, ProductFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);

        if (!string.IsNullOrWhiteSpace(filter.Title))
            query = query.Where(x => x.Title.Contains(filter.Title));
        if (!string.IsNullOrWhiteSpace(filter.TitleEn))
            query = query.Where(x => x.TitleEn.Contains(filter.TitleEn));
        if (filter.BrandId.HasValue)
            query = query.Where(x => x.BrandId == filter.BrandId.Value);
        if (filter.PricingId.HasValue)
            query = query.Where(x => x.PricingId == filter.PricingId.Value);
        if (filter.PlatformId.HasValue)
            query = query.Where(x => x.PlatformId == filter.PlatformId.Value);
        if (filter.CardsRegionId.HasValue)
            query = query.Where(x => x.CardsRegionId == filter.CardsRegionId.Value);
        if (filter.Source.HasValue)
            query = query.Where(x => x.Source == filter.Source.Value);
        if (filter.IsKey.HasValue)
            query = query.Where(x => x.IsKey == filter.IsKey.Value);
        if (filter.ProductType.HasValue)
            query = query.Where(x => x.ProductType == filter.ProductType.Value);
        if (filter.OutOfStock.HasValue)
            query = query.Where(x => x.OutOfStock == filter.OutOfStock.Value);

        return query;
    }
}
