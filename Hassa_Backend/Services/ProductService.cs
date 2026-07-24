using FluentValidation;
using FluentValidation.Results;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Services.Catalog;
using Hassa_Backend.Services.Interfaces;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public sealed class ProductService(
    IUnitOfWork unitOfWork,
    IValidator<ProductCreateDTO> createValidator,
    IValidator<ProductUpdateDTO> updateValidator,
    ICatalogProviderFactory catalogProviderFactory,
    ILogger<ProductService> logger)
    : ServiceBase<Product, ProductDTO, ProductCreateDTO, ProductUpdateDTO, ProductFilterDTO>(
        unitOfWork, createValidator, updateValidator), IProductService
{
    protected override IQueryable<Product> Query(bool trackChanges)
        => Repository.FindAll(trackChanges)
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

    // Everything except price/image/name is sourced from the product's upstream provider
    // (Nojoom or LikeCard, per dto.Source); image/name only fall back to the provider's value
    // when the admin leaves them blank.
    public override async Task<ProductDTO> Create(ProductCreateDTO dto)
    {
        await createValidator.ValidateAndThrowAsync(dto);

        var errors = new List<ValidationFailure>();

        var brandExists = await UnitOfWork.Brand
            .FindByCondition(b => b.Id == dto.BrandId, trackChanges: false)
            .AnyAsync();
        if (!brandExists)
            errors.Add(new ValidationFailure(nameof(dto.BrandId), "Brand not found."));

        var platformExists = await UnitOfWork.Platform
            .FindByCondition(p => p.Id == dto.PlatformId, trackChanges: false)
            .AnyAsync();
        if (!platformExists)
            errors.Add(new ValidationFailure(nameof(dto.PlatformId), "Platform not found."));

        if (errors.Count > 0)
            throw new ValidationException(errors);

        var snapshot = await catalogProviderFactory.Resolve(dto.Source).GetProductAsync(dto.ApiProductId);
        if (!snapshot.Found)
            logger.LogWarning(
                "Product {ApiProductId} from {Source} was not found upstream; creating with admin-supplied data only.",
                dto.ApiProductId, dto.Source);

        Guid? cardsRegionId = null;
        if (dto.CardsRegionId is { } regionId && regionId != Guid.Empty)
        {
            var regionExists = await UnitOfWork.CardsRegion
                .FindByCondition(r => r.Id == regionId, trackChanges: false)
                .AnyAsync();
            if (regionExists)
                cardsRegionId = regionId;
        }

        var entity = new Product
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            ApiProductId = dto.ApiProductId,
            Source = dto.Source,
            ProductType = dto.ProductType,
            IsKey = dto.IsKey,
            IsPublished = dto.IsPublished,
            OrderIndex = dto.OrderIndex,
            OutOfStock = snapshot.OutOfStock,
            Description = !string.IsNullOrWhiteSpace(dto.Description) ? dto.Description : snapshot.Description ?? string.Empty,
            Title = !string.IsNullOrWhiteSpace(dto.Title) ? dto.Title : snapshot.Name ?? string.Empty,
            TitleEn = !string.IsNullOrWhiteSpace(dto.TitleEn) ? dto.TitleEn : snapshot.Name ?? string.Empty,
            ImagePath = !string.IsNullOrWhiteSpace(dto.ImagePath) ? dto.ImagePath : snapshot.ImageUrl ?? string.Empty,
            ImageList = dto.ImageList,
            Currency = dto.Currency,
            Price = dto.Price,
            DiscountAmount = dto.DiscountAmount,
            TaxAmount = dto.TaxAmount,
            CardActualPrice = dto.CardActualPrice,
            CardCurrency = dto.CardCurrency,
            CartLimit = dto.CartLimit,
            BrandId = dto.BrandId,
            PlatformId = dto.PlatformId,
            CardsRegionId = cardsRegionId
        };

        await UnitOfWork.ExecuteInTransactionAsync(_ =>
        {
            Repository.Create(entity);
            return Task.CompletedTask;
        });

        return entity.Adapt<ProductDTO>();
    }
}
