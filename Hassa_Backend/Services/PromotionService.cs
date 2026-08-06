using FluentValidation;
using FluentValidation.Results;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Entities.Core;
using Hassa_Backend.Models.Entities.Store;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services;

public sealed class PromotionService
    : ServiceBase<Promotion, PromotionDTO, PromotionCreateDTO, PromotionUpdateDTO, PromotionFilterDTO>, IPromotionService
{
    private readonly IValidator<PromotionCreateDTO> _createValidator;
    private readonly IValidator<PromotionUpdateDTO> _updateValidator;

    public PromotionService(
        IUnitOfWork unitOfWork,
        IValidator<PromotionCreateDTO> createValidator,
        IValidator<PromotionUpdateDTO> updateValidator)
        : base(unitOfWork, createValidator, updateValidator)
    {
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    protected override IQueryable<Promotion> Query(bool trackChanges)
        => base.Query(trackChanges).Include(p => p.Context);

    protected override IQueryable<Promotion> ApplyFilter(IQueryable<Promotion> query, PromotionFilterDTO filter)
    {
        query = base.ApplyFilter(query, filter);

        if (!string.IsNullOrWhiteSpace(filter.PromoCode))
            query = query.Where(x => x.PromoCode.Contains(filter.PromoCode));
        if (filter.DiscountType.HasValue)
            query = query.Where(x => x.DiscountType == filter.DiscountType.Value);
        if (filter.DiscountAmount.HasValue)
            query = query.Where(x => x.DiscountAmount == filter.DiscountAmount.Value);
        if (filter.Active.HasValue)
            query = query.Where(x => x.Active == filter.Active.Value);
        if (filter.AvailableAt.HasValue)
            query = query.Where(x => x.StartAt <= filter.AvailableAt.Value && x.EndAt >= filter.AvailableAt.Value);

        return query;
    }

    public override async Task<PagedList<object>> GetAll(PromotionFilterDTO filter)
    {
        var query = ApplyFilter(Query(trackChanges: false), filter);
        query = ApplySearch(query, filter.Search);
        query = ApplySort(query, filter.SortBy, filter.SortDir);

        var paged = await PagedList<Promotion>.Create(query, filter.PageNumber, filter.PageSize);
        var shaped = paged.Items.Select(ToDto).ShapeData(filter.Fields).ToList();
        return new PagedList<object>(shaped, paged.PageNumber, paged.PageSize, paged.TotalCount);
    }

    public override async Task<PromotionDTO?> GetById(Guid id)
    {
        var promotion = await Query(trackChanges: false).FirstOrDefaultAsync(p => p.Id == id);
        return promotion is null ? null : ToDto(promotion);
    }

    public async Task<PagedList<PromotionContextDTO>> GetContextsAsync(
        PromotionContextFilterDTO filter,
        CancellationToken cancellationToken = default)
    {
        var query = Query(trackChanges: false).Where(p => p.Context != null);

        if (filter.Id.HasValue)
            query = query.Where(p => p.Context.Id == filter.Id.Value);
        if (filter.PromotionId.HasValue)
            query = query.Where(p => p.Id == filter.PromotionId.Value);
        if (filter.Context.HasValue)
            query = query.Where(p => p.Context.Context == filter.Context.Value);
        if (filter.ContextId.HasValue)
            query = query.Where(p => p.Context.ContextIds.Contains(filter.ContextId.Value));
        if (!string.IsNullOrWhiteSpace(filter.PhoneNumber))
        {
            var phoneNumber = NormalizePhoneNumber(filter.PhoneNumber);
            query = query.Where(p => p.Context.PhoneNumbers.Contains(phoneNumber));
        }
        if (filter.StartDate.HasValue)
            query = query.Where(p => p.Context.CreatedAt >= filter.StartDate.Value);
        if (filter.EndDate.HasValue)
            query = query.Where(p => p.Context.CreatedAt <= filter.EndDate.Value);

        query = query.OrderByDescending(p => p.Context.CreatedAt);
        var totalCount = await query.CountAsync(cancellationToken);
        var pageNumber = Math.Max(1, filter.PageNumber);
        var pageSize = Math.Max(1, filter.PageSize);
        var contexts = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(p => p.Context)
            .ToListAsync(cancellationToken);

        return new PagedList<PromotionContextDTO>(
            contexts.Select(ToContextDto).ToList(),
            pageNumber,
            pageSize,
            totalCount);
    }

    public async Task<PromotionContextDTO?> GetContextByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var context = await Query(trackChanges: false)
            .Where(p => p.Context.Id == id)
            .Select(p => p.Context)
            .FirstOrDefaultAsync(cancellationToken);
        return context is null ? null : ToContextDto(context);
    }

    public async Task<PromotionContextDTO?> GetContextByPromotionIdAsync(
        Guid promotionId,
        CancellationToken cancellationToken = default)
    {
        var context = await Query(trackChanges: false)
            .Where(p => p.Id == promotionId)
            .Select(p => p.Context)
            .FirstOrDefaultAsync(cancellationToken);
        return context is null ? null : ToContextDto(context);
    }

    public override async Task<PromotionDTO> Create(PromotionCreateDTO dto)
    {
        await _createValidator.ValidateAndThrowAsync(dto);
        Normalize(dto);
        await EnsurePromoCodeIsUniqueAsync(dto.PromoCode);
        await EnsureContextIdsExistAsync(dto.Context);

        var now = DateTime.UtcNow;
        var promotion = new Promotion
        {
            Id = Guid.NewGuid(),
            CreatedAt = now,
            PromoCode = dto.PromoCode,
            DiscountType = dto.DiscountType,
            DiscountAmount = dto.DiscountAmount,
            StartAt = dto.StartAt,
            EndAt = dto.EndAt,
            Active = dto.Active,
            TotalUsagePerUser = dto.TotalUsagePerUser,
            TotalUsage = dto.TotalUsage,
            Context = new PromotionContext
            {
                Id = Guid.NewGuid(),
                CreatedAt = now,
                Context = dto.Context.Context,
                ContextIds = dto.Context.ContextIds,
                PhoneNumbers = dto.Context.PhoneNumbers
            }
        };

        await UnitOfWork.ExecuteInTransactionAsync(_ =>
        {
            Repository.Create(promotion);
            return Task.CompletedTask;
        });

        return ToDto(promotion);
    }

    public override async Task<PromotionDTO?> Update(Guid id, PromotionUpdateDTO dto)
    {
        await _updateValidator.ValidateAndThrowAsync(dto);
        Normalize(dto);
        await EnsurePromoCodeIsUniqueAsync(dto.PromoCode, id);
        await EnsureContextIdsExistAsync(dto.Context);

        var promotion = await Query(trackChanges: true)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (promotion is null)
            return null;

        promotion.PromoCode = dto.PromoCode;
        promotion.DiscountType = dto.DiscountType;
        promotion.DiscountAmount = dto.DiscountAmount;
        promotion.StartAt = dto.StartAt;
        promotion.EndAt = dto.EndAt;
        promotion.Active = dto.Active;
        promotion.TotalUsagePerUser = dto.TotalUsagePerUser;
        promotion.TotalUsage = dto.TotalUsage;
        promotion.UpdatedAt = DateTime.UtcNow;

        if (promotion.Context is null)
        {
            promotion.Context = new PromotionContext
            {
                CreatedAt = DateTime.UtcNow,
                Context = dto.Context.Context,
                ContextIds = dto.Context.ContextIds,
                PhoneNumbers = dto.Context.PhoneNumbers
            };
        }
        else
        {
            promotion.Context.Context = dto.Context.Context;
            promotion.Context.ContextIds = dto.Context.ContextIds;
            promotion.Context.PhoneNumbers = dto.Context.PhoneNumbers;
            promotion.Context.UpdatedAt = DateTime.UtcNow;
        }

        await UnitOfWork.ExecuteInTransactionAsync(_ =>
        {
            return Task.CompletedTask;
        });

        return ToDto(promotion);
    }

    public async Task<PromotionEvaluation> EvaluateAsync(
        Guid? promotionId,
        string? promoCode,
        Guid userId,
        string? phoneNumber,
        IReadOnlyCollection<OrderItem> orderItems,
        CancellationToken cancellationToken = default)
    {
        if (!promotionId.HasValue && string.IsNullOrWhiteSpace(promoCode))
            throw new InvalidOperationException("A promotion ID or promo code is required.");

        var normalizedCode = string.IsNullOrWhiteSpace(promoCode) ? null : NormalizePromoCode(promoCode);
        var query = Query(trackChanges: false);
        if (promotionId.HasValue)
            query = query.Where(p => p.Id == promotionId.Value);
        if (normalizedCode is not null)
            query = query.Where(p => p.PromoCode == normalizedCode);

        var promotion = await query.FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("The promo code was not found.");

        var now = DateTime.UtcNow;
        if (!promotion.Active)
            throw new InvalidOperationException("The promo code is inactive.");
        if (now < promotion.StartAt)
            throw new InvalidOperationException("The promo code is not active yet.");
        if (now > promotion.EndAt)
            throw new InvalidOperationException("The promo code has expired.");

        EnsurePhoneNumberIsEligible(promotion.Context, phoneNumber);

        var countedOrders = UnitOfWork.Order.FindByCondition(
            o => o.PromotionId == promotion.Id
                 && o.Status != OrderStatus.Draft
                 && o.Status != OrderStatus.Cancelled
                 && o.Status != OrderStatus.Rejected
                 && o.Status != OrderStatus.Refunded,
            trackChanges: false);

        if (promotion.TotalUsage > 0 && await countedOrders.CountAsync(cancellationToken) >= promotion.TotalUsage)
            throw new InvalidOperationException("The promo code has reached its total usage limit.");

        if (promotion.TotalUsagePerUser > 0
            && await countedOrders.CountAsync(o => o.UserId == userId, cancellationToken) >= promotion.TotalUsagePerUser)
            throw new InvalidOperationException("You have reached the usage limit for this promo code.");

        var eligibleItems = orderItems.Where(item => IsItemEligible(item, promotion.Context)).ToList();
        if (eligibleItems.Count == 0)
            throw new InvalidOperationException("The promo code does not apply to any product in the cart.");

        var eligibleAmount = eligibleItems.Sum(item => Math.Max(0, item.Subtotal - item.DiscountAmount));
        var discount = promotion.DiscountType switch
        {
            DiscountType.Percentage => decimal.Round(
                eligibleAmount * promotion.DiscountAmount / 100m,
                2,
                MidpointRounding.AwayFromZero),
            DiscountType.Fixed => Math.Min(promotion.DiscountAmount, eligibleAmount),
            _ => throw new InvalidOperationException("The promo code has an unsupported discount type.")
        };

        if (discount <= 0)
            throw new InvalidOperationException("The promo code does not produce a discount for this cart.");

        return new PromotionEvaluation(promotion.Id, promotion.PromoCode, discount);
    }

    private async Task EnsurePromoCodeIsUniqueAsync(string promoCode, Guid? exceptId = null)
    {
        var exists = await Repository.FindByCondition(
                p => p.PromoCode == promoCode && (!exceptId.HasValue || p.Id != exceptId.Value),
                trackChanges: false)
            .AnyAsync();
        if (exists)
            throw new ValidationException([
                new ValidationFailure(nameof(PromotionCreateDTO.PromoCode), "A promotion with this promo code already exists.")
            ]);
    }

    private async Task EnsureContextIdsExistAsync(PromotionContextWriteDTO context)
    {
        if (context.ContextIds.Length == 0)
            return;

        var existingCount = context.Context switch
        {
            PromotionContextType.Product => await UnitOfWork.Product
                .FindByCondition(p => context.ContextIds.Contains(p.Id), trackChanges: false)
                .CountAsync(),
            PromotionContextType.Platform => await UnitOfWork.Platform
                .FindByCondition(p => context.ContextIds.Contains(p.Id), trackChanges: false)
                .CountAsync(),
            _ => 0
        };

        if (existingCount != context.ContextIds.Length)
            throw new ValidationException([
                new ValidationFailure("Context.ContextIds", "One or more promotion context IDs do not exist.")
            ]);
    }

    private static bool IsItemEligible(OrderItem item, PromotionContext? context)
    {
        if (context is null || context.ContextIds.Length == 0)
            return true;

        return context.Context switch
        {
            PromotionContextType.Product => context.ContextIds.Contains(item.ProductId),
            PromotionContextType.Platform => context.ContextIds.Contains(item.Product.PlatformId),
            _ => false
        };
    }

    private static void EnsurePhoneNumberIsEligible(PromotionContext? context, string? phoneNumber)
    {
        if (context is null || context.PhoneNumbers.Length == 0)
            return;

        var normalizedPhone = NormalizePhoneNumber(phoneNumber);
        if (string.IsNullOrEmpty(normalizedPhone) || !context.PhoneNumbers.Contains(normalizedPhone, StringComparer.Ordinal))
            throw new InvalidOperationException("The promo code is not available for this phone number.");
    }

    private static void Normalize(PromotionCreateDTO dto)
    {
        dto.PromoCode = NormalizePromoCode(dto.PromoCode);
        dto.StartAt = NormalizeDateTime(dto.StartAt);
        dto.EndAt = NormalizeDateTime(dto.EndAt);
        Normalize(dto.Context);
    }

    private static void Normalize(PromotionUpdateDTO dto)
    {
        dto.PromoCode = NormalizePromoCode(dto.PromoCode);
        dto.StartAt = NormalizeDateTime(dto.StartAt);
        dto.EndAt = NormalizeDateTime(dto.EndAt);
        Normalize(dto.Context);
    }

    private static void Normalize(PromotionContextWriteDTO context)
    {
        context.ContextIds = context.ContextIds.Distinct().ToArray();
        context.PhoneNumbers = context.PhoneNumbers
            .Select(NormalizePhoneNumber)
            .Where(number => !string.IsNullOrEmpty(number))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    private static string NormalizePromoCode(string promoCode)
        => promoCode.Trim().ToUpperInvariant();

    private static DateTime NormalizeDateTime(DateTime value)
        => value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };

    private static string NormalizePhoneNumber(string? phoneNumber)
    {
        var digits = new string((phoneNumber ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digits.StartsWith("00964", StringComparison.Ordinal))
            digits = digits[5..];
        else if (digits.StartsWith("964", StringComparison.Ordinal) && digits.Length > 10)
            digits = digits[3..];
        if (digits.StartsWith('0') && digits.Length == 11)
            digits = digits[1..];
        return digits;
    }

    private static PromotionDTO ToDto(Promotion promotion)
    {
        var context = promotion.Context;
        return new PromotionDTO
        {
            Id = promotion.Id,
            CreatedAt = promotion.CreatedAt,
            UpdatedAt = promotion.UpdatedAt,
            PromoCode = promotion.PromoCode,
            DiscountType = promotion.DiscountType,
            DiscountAmount = promotion.DiscountAmount,
            StartAt = promotion.StartAt,
            EndAt = promotion.EndAt,
            Active = promotion.Active,
            TotalUsagePerUser = promotion.TotalUsagePerUser,
            TotalUsage = promotion.TotalUsage,
            Context = context is null ? new PromotionContextDTO() : ToContextDto(context)
        };
    }

    private static PromotionContextDTO ToContextDto(PromotionContext context)
        => new()
        {
            Id = context.Id,
            CreatedAt = context.CreatedAt,
            UpdatedAt = context.UpdatedAt,
            PromotionId = context.PromotionId,
            Context = context.Context,
            ContextIds = context.ContextIds.ToArray(),
            PhoneNumbers = context.PhoneNumbers.ToArray()
        };
}
