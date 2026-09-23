using FluentValidation;
using FluentValidation.Results;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Catalog;
using Hassa_Backend.Services.Interfaces;
using Hassa_Backend.Validators;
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
        if (filter.Source is { Length: > 0 })
            query = query.Where(x => filter.Source.Contains(x.Source));
        if (filter.IsKey.HasValue)
            query = query.Where(x => x.IsKey == filter.IsKey.Value);
        if (filter.ProductType is { Length: > 0 })
            query = query.Where(x => filter.ProductType.Contains(x.ProductType));
        if (filter.OutOfStock.HasValue)
            query = query.Where(x => x.OutOfStock == filter.OutOfStock.Value);
        if (filter.IsPublished.HasValue)
            query = query.Where(x => x.IsPublished == filter.IsPublished.Value);
        if (filter.IsSubscription.HasValue)
            query = query.Where(x => x.IsSubscription == filter.IsSubscription.Value);

        return query;
    }

    public async Task<ProductDTO?> GetById(Guid id, bool? outOfStock)
    {
        var query = Query(trackChanges: false).Where(product => product.Id == id);

        if (outOfStock.HasValue)
            query = query.Where(product => product.OutOfStock == outOfStock.Value);

        return await query
            .ProjectToType<ProductDTO>()
            .FirstOrDefaultAsync();
    }

    // Everything except price/image/name is sourced from the product's upstream provider
    // (Nojoom or LikeCard, per dto.Source); image/name only fall back to the provider's value
    // when the admin leaves them blank.
    public override async Task<ProductDTO> Create(ProductCreateDTO dto)
    {
        await createValidator.ValidateAndThrowAsync(dto);

        await ValidateRequiredReferencesAsync(dto.BrandId, dto.PlatformId);

        var snapshot = await catalogProviderFactory.Resolve(dto.Source).GetProductAsync(dto.ApiProductId);
        if (!snapshot.Found)
        {
            logger.LogWarning(
                "Rejected product {ApiProductId} from {Source} because it was not found upstream.",
                dto.ApiProductId,
                dto.Source);

            throw new ValidationException([
                new ValidationFailure(
                    nameof(dto.ApiProductId),
                    $"Product '{dto.ApiProductId}' was not found in the {dto.Source} catalog.")
            ]);
        }

        var cardActualPrice = dto.CardActualPrice
            ?? (dto.Source == ProductSource.LikeCard ? snapshot.ReferencePrice : null);
        var cardCurrency = !string.IsNullOrWhiteSpace(dto.CardCurrency)
            ? dto.CardCurrency
            : dto.Source == ProductSource.LikeCard && cardActualPrice.HasValue
                ? "USD"
                : null;

        var entity = new Product
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            ApiProductId = dto.ApiProductId,
            Source = dto.Source,
            ProductType = dto.ProductType,
            PremiumPlanId = dto.PremiumPlanId,
            IsKey = dto.IsKey,
            IsPublished = dto.IsPublished,
            IsSubscription = dto.IsSubscription,
            OrderIndex = dto.OrderIndex,
            OutOfStock = snapshot.OutOfStock,
            Description = !string.IsNullOrWhiteSpace(dto.Description) ? dto.Description : snapshot.Description ?? string.Empty,
            DescriptionEn = !string.IsNullOrWhiteSpace(dto.DescriptionEn) ? dto.DescriptionEn : snapshot.Description ?? string.Empty,
            Instructions = dto.Instructions ?? string.Empty,
            InstructionsEn = dto.InstructionsEn ?? string.Empty,
            Title = !string.IsNullOrWhiteSpace(dto.Title) ? dto.Title : snapshot.Name ?? string.Empty,
            TitleEn = !string.IsNullOrWhiteSpace(dto.TitleEn) ? dto.TitleEn : snapshot.Name ?? string.Empty,
            ImagePath = !string.IsNullOrWhiteSpace(dto.ImagePath) ? dto.ImagePath : SafeProviderImageUrl(snapshot.ImageUrl),
            ImageList = dto.ImageList,
            Currency = dto.Currency,
            Price = dto.Price,
            DiscountAmount = dto.DiscountAmount,
            TaxAmount = dto.TaxAmount,
            CardActualPrice = cardActualPrice,
            CardCurrency = cardCurrency,
            CartLimit = dto.CartLimit,
            BrandId = dto.BrandId,
            PlatformId = dto.PlatformId,
        };

        await UnitOfWork.ExecuteInTransactionAsync(_ =>
        {
            Repository.Create(entity);
            return Task.CompletedTask;
        });

        return entity.Adapt<ProductDTO>();
    }

    public override async Task<ProductDTO?> Update(Guid id, ProductUpdateDTO dto)
    {
        await updateValidator.ValidateAndThrowAsync(dto);

        var entity = await Repository
            .FindByCondition(product => product.Id == id, trackChanges: true)
            .FirstOrDefaultAsync();
        if (entity is null)
            return null;

        await ValidateRequiredReferencesAsync(dto.BrandId, dto.PlatformId);

        var description = entity.Description;
        var descriptionEn = entity.DescriptionEn;
        var instructions = entity.Instructions;
        var instructionsEn = entity.InstructionsEn;

        dto.Adapt(entity);
        entity.Id = id;
        // Descriptions/instructions are optional on update - an older client that doesn't send
        // them must not wipe the stored text (Mapster copies nulls over by default).
        entity.Description = dto.Description ?? description;
        entity.DescriptionEn = dto.DescriptionEn ?? descriptionEn;
        entity.Instructions = dto.Instructions ?? instructions;
        entity.InstructionsEn = dto.InstructionsEn ?? instructionsEn;
        entity.UpdatedAt = DateTime.UtcNow;

        await UnitOfWork.ExecuteInTransactionAsync(_ =>
        {
            Repository.Update(entity);
            return Task.CompletedTask;
        });

        return entity.Adapt<ProductDTO>();
    }

    public async Task<ProductDTO?> Patch(Guid id, ProductPatchDTO dto)
    {
        var entity = await Repository
            .FindByCondition(product => product.Id == id, trackChanges: true)
            .FirstOrDefaultAsync();
        if (entity is null)
            return null;

        if (dto.IsSubscription == true &&
            entity.ProductType == ProductType.CardPremium &&
            string.IsNullOrWhiteSpace(entity.PremiumPlanId))
        {
            throw new ValidationException([
                new ValidationFailure(
                    nameof(ProductPatchDTO.IsSubscription),
                    "A BeIN subscription product requires a premium plan ID.")
            ]);
        }

        if (dto.IsSubscription.HasValue)
            entity.IsSubscription = dto.IsSubscription.Value;

        entity.UpdatedAt = DateTime.UtcNow;

        await UnitOfWork.ExecuteInTransactionAsync(_ =>
        {
            Repository.Update(entity);
            return Task.CompletedTask;
        });

        return entity.Adapt<ProductDTO>();
    }

    public override async Task<bool> Delete(Guid id)
    {
        var product = await Repository
            .FindByCondition(candidate => candidate.Id == id, trackChanges: true)
            .FirstOrDefaultAsync();
        if (product is null)
            return false;

        var belongsToActiveOrder = await UnitOfWork.OrderItem
            .FindByCondition(
                item => item.ProductId == id
                        && (item.Order.Status == OrderStatus.Pending
                            || item.Order.Status == OrderStatus.Confirmed
                            || item.Order.Status == OrderStatus.Processing
                            || item.Order.Status == OrderStatus.Sent),
                trackChanges: false)
            .AnyAsync();
        if (belongsToActiveOrder)
        {
            throw new ValidationException([
                new ValidationFailure(
                    nameof(ProductDTO.Id),
                    "The product cannot be deleted while it belongs to an active order.")
            ]);
        }

        var affectedOffers = await UnitOfWork.Offer
            .FindByCondition(
                offer => offer.Items.Any(item => item.ProductId == id),
                trackChanges: true)
            .ToListAsync();

        var now = DateTime.UtcNow;
        product.IsDeleted = true;
        product.DeletedAt = now;
        product.UpdatedAt = now;

        foreach (var offer in affectedOffers)
        {
            offer.IsActive = false;
            offer.UpdatedAt = now;
        }

        await UnitOfWork.ExecuteInTransactionAsync(_ =>
        {
            Repository.Update(product);
            foreach (var offer in affectedOffers)
                UnitOfWork.Offer.Update(offer);
            return Task.CompletedTask;
        });

        logger.LogInformation(
            "Soft-deleted product {ProductId} and disabled {OfferCount} affected offers.",
            id,
            affectedOffers.Count);

        return true;
    }

    // Image URL returned by the upstream catalog provider (Nojoom / LikeCard). It is not
    // attacker-controlled, but a spoofed or compromised provider response must not be able
    // to plant a "javascript:", "data:" or plain-HTTP image reference on a product (M-06).
    private static string SafeProviderImageUrl(string? providerImageUrl)
    {
        if (string.IsNullOrWhiteSpace(providerImageUrl))
            return string.Empty;

        var url = providerImageUrl.Trim();

        if (AssetPathRules.IsSiteRelativeAssetPath(url))
            return url;

        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
            uri.Scheme == Uri.UriSchemeHttps &&
            string.IsNullOrEmpty(uri.UserInfo) &&
            uri.IsDefaultPort)
            return url;

        return string.Empty;
    }

    private async Task ValidateRequiredReferencesAsync(Guid brandId, Guid platformId)
    {
        var errors = new List<ValidationFailure>();

        var brandExists = await UnitOfWork.Brand
            .FindByCondition(brand => brand.Id == brandId, trackChanges: false)
            .AnyAsync();
        if (!brandExists)
            errors.Add(new ValidationFailure(nameof(ProductUpdateDTO.BrandId), "Brand not found."));

        var platformExists = await UnitOfWork.Platform
            .FindByCondition(platform => platform.Id == platformId, trackChanges: false)
            .AnyAsync();
        if (!platformExists)
            errors.Add(new ValidationFailure(nameof(ProductUpdateDTO.PlatformId), "Platform not found."));

        if (errors.Count > 0)
            throw new ValidationException(errors);
    }

}
