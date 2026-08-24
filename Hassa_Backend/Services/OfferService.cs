using FluentValidation;
using FluentValidation.Results;
using Hassa_Backend.Helpers;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public sealed class OfferService(
    IUnitOfWork unitOfWork,
    IValidator<CreateOfferRequest> createValidator,
    IValidator<UpdateOfferRequest> updateValidator) : IOfferService
{
    public static decimal CalculateOriginalPrice(IEnumerable<decimal> prices) => prices.Sum();

    public static decimal CalculateDiscount(decimal discountPrice) => discountPrice;

    public static decimal CalculateFinalPrice(decimal originalPrice, decimal discount)
        => Math.Max(originalPrice - discount, 0m);

    private static DateTime ToUtc(DateTime value)
        => value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };

    public async Task<PagedList<object>> GetAll(OfferFilterDTO filter)
    {
        var now = DateTime.UtcNow;
        var query = unitOfWork.Offer
            .FindAll(trackChanges: false)
            .IgnoreQueryFilters()
            .Where(o => !o.IsDeleted);

        if (filter.Id.HasValue)
            query = query.Where(o => o.Id == filter.Id.Value);

        if (filter.FromDate.HasValue)
        {
            var fromDate = ToUtc(filter.FromDate.Value);
            query = query.Where(o => o.EndDate >= fromDate);
        }

        if (filter.ToDate.HasValue)
        {
            var toDate = ToUtc(filter.ToDate.Value);
            query = query.Where(o => o.StartDate <= toDate);
        }

        if (filter.IsActive.HasValue)
        {
            query = filter.IsActive.Value
                ? query.Where(o =>
                    o.IsActive
                    && now >= o.StartDate
                    && now <= o.EndDate
                    && o.Items.Any(i => !i.IsDeleted)
                    && !o.Items.Any(i =>
                        !i.IsDeleted
                        && (i.Product.IsDeleted || !i.Product.IsPublished || i.Product.OutOfStock)))
                : query.Where(o =>
                    !o.IsActive
                    || now < o.StartDate
                    || now > o.EndDate
                    || !o.Items.Any(i => !i.IsDeleted)
                    || o.Items.Any(i =>
                        !i.IsDeleted
                        && (i.Product.IsDeleted || !i.Product.IsPublished || i.Product.OutOfStock)));
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.ToLower();
            query = query.Where(o => o.Title.ToLower().Contains(term));
        }

        var projected = query.Select(o => new OfferProjection
        {
            Offer = o,
            OriginalPrice = o.Items.Where(i => !i.IsDeleted).Sum(i => (decimal?)i.Product.Price) ?? 0m,
            ItemCount = o.Items.Count(i => !i.IsDeleted),
            HasUnavailableProduct = o.Items.Any(i =>
                !i.IsDeleted
                && (i.Product.IsDeleted || !i.Product.IsPublished || i.Product.OutOfStock)),
            Items = o.Items
                .Where(i => !i.IsDeleted)
                .OrderBy(i => i.DisplayOrder)
                .Select(i => new OfferItemResponse
                {
                    ProductId = i.ProductId,
                    ProductName = i.Product.Title,
                    ProductImage = i.Product.ImagePath,
                    Price = i.Product.Price,
                    DisplayOrder = i.DisplayOrder,
                    IsAvailable = !i.Product.IsDeleted && i.Product.IsPublished && !i.Product.OutOfStock,
                    UnavailableReason = i.Product.IsDeleted
                        ? "The product was deleted."
                        : !i.Product.IsPublished
                            ? "The product is not published."
                            : i.Product.OutOfStock
                                ? "The product is out of stock."
                                : null
                })
                .ToList()
        });

        projected = ApplySort(projected, filter.SortBy, filter.SortDir);

        var paged = await PagedList<OfferProjection>.Create(projected, filter.PageNumber, filter.PageSize);

        var items = paged.Items
            .Select(p =>
            {
                var discount = CalculateDiscount(p.Offer.DiscountPrice);
                var unavailableReason = GetProjectedUnavailableReason(p, now);
                return (object)new OfferSummaryResponse
                {
                    Id = p.Offer.Id,
                    Title = p.Offer.Title,
                    ImagePath = p.Offer.ImagePath,
                    IsActive = unavailableReason is null,
                    UnavailableReason = unavailableReason,
                    OriginalPrice = p.OriginalPrice,
                    DiscountAmount = discount,
                    FinalPrice = CalculateFinalPrice(p.OriginalPrice, discount),
                    StartDate = p.Offer.StartDate,
                    EndDate = p.Offer.EndDate,
                    ItemCount = p.ItemCount,
                    Items = p.Items
                };
            })
            .ToList();

        return new PagedList<object>(items, paged.PageNumber, paged.PageSize, paged.TotalCount);
    }

    public async Task<OfferResponse?> GetById(Guid id)
    {
        var offer = await unitOfWork.Offer
            .FindByCondition(o => o.Id == id, trackChanges: false)
            .IgnoreQueryFilters()
            .Where(o => !o.IsDeleted)
            .Include(o => o.Items.Where(i => !i.IsDeleted))
                .ThenInclude(i => i.Product)
            .FirstOrDefaultAsync();

        return offer is null ? null : MapToResponse(offer);
    }

    public async Task<OfferResponse> Create(CreateOfferRequest request)
    {
        await createValidator.ValidateAndThrowAsync(request);
        await EnsureOfferProductsAsync(
            request.Items.Select(i => i.ProductId),
            request.DiscountPrice,
            request.IsActive);

        var now = DateTime.UtcNow;
        var offer = new Offer
        {
            Id = Guid.NewGuid(),
            Title = request.Title,
            Description = request.Description,
            ImagePath = request.ImagePath,
            DiscountPrice = request.DiscountPrice,
            IsActive = request.IsActive,
            StartDate = ToUtc(request.StartDate),
            EndDate = ToUtc(request.EndDate),
            CreatedAt = now,
            Items = request.Items
                .Select(i => new OfferItem
                {
                    Id = Guid.NewGuid(),
                    ProductId = i.ProductId,
                    DisplayOrder = i.DisplayOrder,
                    CreatedAt = now
                })
                .ToList()
        };

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            unitOfWork.Offer.Create(offer);
            return Task.CompletedTask;
        });

        return (await GetById(offer.Id))!;
    }

    public async Task<OfferResponse?> Update(Guid id, UpdateOfferRequest request)
    {
        await updateValidator.ValidateAndThrowAsync(request);

        var offer = await unitOfWork.Offer
            .FindByCondition(o => o.Id == id, trackChanges: true)
            .Include(o => o.Items)
            .FirstOrDefaultAsync();

        if (offer is null)
            return null;

        await EnsureOfferProductsAsync(
            request.Items.Select(i => i.ProductId),
            request.DiscountPrice,
            request.IsActive);

        var now = DateTime.UtcNow;
        offer.Title = request.Title;
        offer.Description = request.Description;
        offer.ImagePath = request.ImagePath;
        offer.DiscountPrice = request.DiscountPrice;
        offer.IsActive = request.IsActive;
        offer.StartDate = ToUtc(request.StartDate);
        offer.EndDate = ToUtc(request.EndDate);
        offer.UpdatedAt = now;

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            foreach (var existing in offer.Items.ToList())
                unitOfWork.OfferItem.Delete(existing);

            foreach (var item in request.Items)
            {
                unitOfWork.OfferItem.Create(new OfferItem
                {
                    Id = Guid.NewGuid(),
                    OfferId = offer.Id,
                    ProductId = item.ProductId,
                    DisplayOrder = item.DisplayOrder,
                    CreatedAt = now
                });
            }

            return Task.CompletedTask;
        });

        return await GetById(offer.Id);
    }

    public async Task<bool> Delete(Guid id)
    {
        var offer = await unitOfWork.Offer
            .FindByCondition(o => o.Id == id, trackChanges: true)
            .Include(o => o.Items)
            .FirstOrDefaultAsync();

        if (offer is null)
            return false;

        await unitOfWork.ExecuteInTransactionAsync(_ =>
        {
            foreach (var item in offer.Items.ToList())
                unitOfWork.OfferItem.Delete(item);

            unitOfWork.Offer.Delete(offer);
            return Task.CompletedTask;
        });

        return true;
    }

    private async Task EnsureOfferProductsAsync(
        IEnumerable<Guid> productIds,
        decimal discountPrice,
        bool requireAvailable)
    {
        var ids = productIds.Distinct().ToList();
        if (ids.Count == 0)
            return;

        var products = await unitOfWork.Product
            .FindByCondition(p => ids.Contains(p.Id), trackChanges: false)
            .IgnoreQueryFilters()
            .Select(p => new
            {
                p.Id,
                p.IsDeleted,
                p.IsPublished,
                p.OutOfStock,
                p.Currency,
                p.Price,
                p.DiscountAmount
            })
            .ToListAsync();

        var missing = ids.Except(products.Select(p => p.Id)).ToList();
        if (missing.Count > 0)
        {
            var failure = new ValidationFailure(
                nameof(CreateOfferRequest.Items),
                $"The following products do not exist: {string.Join(", ", missing)}.");
            throw new ValidationException(new[] { failure });
        }

        var deleted = products.Where(p => p.IsDeleted).Select(p => p.Id).ToList();
        if (deleted.Count > 0)
        {
            var failure = new ValidationFailure(
                nameof(CreateOfferRequest.Items),
                $"Deleted products cannot be used in an offer: {string.Join(", ", deleted)}.");
            throw new ValidationException(new[] { failure });
        }

        if (requireAvailable)
        {
            var unavailable = products
                .Where(p => !p.IsPublished || p.OutOfStock)
                .Select(p => p.Id)
                .ToList();
            if (unavailable.Count > 0)
            {
                var failure = new ValidationFailure(
                    nameof(CreateOfferRequest.Items),
                    $"An active offer cannot contain unpublished or out-of-stock products: {string.Join(", ", unavailable)}.");
                throw new ValidationException(new[] { failure });
            }
        }

        if (products.Select(p => p.Currency.ToUpperInvariant()).Distinct().Count() != 1)
        {
            var failure = new ValidationFailure(
                nameof(CreateOfferRequest.Items),
                "All products in an offer must use the same currency.");
            throw new ValidationException(new[] { failure });
        }

        var availableTotal = products.Sum(p => Math.Max(0, p.Price - p.DiscountAmount));
        if (discountPrice > availableTotal)
        {
            var failure = new ValidationFailure(
                nameof(CreateOfferRequest.DiscountPrice),
                "The offer discount cannot exceed the combined product price after product discounts.");
            throw new ValidationException(new[] { failure });
        }
    }

    private static OfferResponse MapToResponse(Offer offer)
    {
        var now = DateTime.UtcNow;
        var configuredItems = offer.Items
            .Where(i => !i.IsDeleted)
            .OrderBy(i => i.DisplayOrder)
            .ToList();

        var original = CalculateOriginalPrice(configuredItems.Select(i => i.Product.Price));
        var discount = CalculateDiscount(offer.DiscountPrice);
        var final = CalculateFinalPrice(original, discount);
        var unavailableReason = OfferAvailability.GetOfferUnavailableReason(offer, now);

        return new OfferResponse
        {
            Id = offer.Id,
            Title = offer.Title,
            Description = offer.Description,
            ImagePath = offer.ImagePath,
            IsActive = unavailableReason is null,
            UnavailableReason = unavailableReason,
            OriginalPrice = original,
            DiscountAmount = discount,
            FinalPrice = final,
            StartDate = offer.StartDate,
            EndDate = offer.EndDate,
            Items = configuredItems
                .Select(i => new OfferItemResponse
                {
                    ProductId = i.ProductId,
                    ProductName = i.Product.Title,
                    ProductImage = i.Product.ImagePath,
                    Price = i.Product.Price,
                    DisplayOrder = i.DisplayOrder,
                    IsAvailable = OfferAvailability.IsProductAvailable(i.Product),
                    UnavailableReason = OfferAvailability.GetProductUnavailableReason(i.Product)
                })
                .ToList()
        };
    }

    private static string? GetProjectedUnavailableReason(OfferProjection projection, DateTime now)
    {
        if (!projection.Offer.IsActive)
            return "The offer is disabled.";
        if (now < projection.Offer.StartDate)
            return "The offer has not started.";
        if (now > projection.Offer.EndDate)
            return "The offer has expired.";
        if (projection.ItemCount == 0)
            return "The offer contains no products.";
        if (projection.HasUnavailableProduct)
            return "The offer contains one or more unavailable products.";

        return null;
    }

    private static IQueryable<OfferProjection> ApplySort(
        IQueryable<OfferProjection> query, string? sortBy, string? sortDir)
    {
        var desc = string.Equals(sortDir, "desc", StringComparison.OrdinalIgnoreCase);

        return sortBy?.ToLowerInvariant() switch
        {
            "title" => desc
                ? query.OrderByDescending(p => p.Offer.Title)
                : query.OrderBy(p => p.Offer.Title),
            "startdate" => desc
                ? query.OrderByDescending(p => p.Offer.StartDate)
                : query.OrderBy(p => p.Offer.StartDate),
            "enddate" => desc
                ? query.OrderByDescending(p => p.Offer.EndDate)
                : query.OrderBy(p => p.Offer.EndDate),
            "finalprice" => desc
                ? query.OrderByDescending(p => p.OriginalPrice - p.Offer.DiscountPrice)
                : query.OrderBy(p => p.OriginalPrice - p.Offer.DiscountPrice),
            "createdat" => desc
                ? query.OrderByDescending(p => p.Offer.CreatedAt)
                : query.OrderBy(p => p.Offer.CreatedAt),
            "updatedat" => desc
                ? query.OrderByDescending(p => p.Offer.UpdatedAt)
                : query.OrderBy(p => p.Offer.UpdatedAt),
            _ => query
                .OrderByDescending(p => p.Offer.UpdatedAt ?? p.Offer.CreatedAt)
                .ThenByDescending(p => p.Offer.Id)
        };
    }

    private sealed class OfferProjection
    {
        public Offer Offer { get; set; } = default!;
        public decimal OriginalPrice { get; set; }
        public int ItemCount { get; set; }
        public bool HasUnavailableProduct { get; set; }
        public List<OfferItemResponse> Items { get; set; } = new();
    }
}
