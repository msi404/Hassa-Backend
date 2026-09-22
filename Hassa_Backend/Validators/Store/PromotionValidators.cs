using FluentValidation;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Validators.Store;

public sealed class PromotionCreateDTOValidator : AbstractValidator<PromotionCreateDTO>
{
    public PromotionCreateDTOValidator()
    {
        AddRules();
    }

    private void AddRules()
    {
        RuleFor(x => x.PromoCode).NotEmpty().MaximumLength(64);
        RuleFor(x => x.DiscountType).IsInEnum();
        RuleFor(x => x.DiscountAmount).GreaterThan(0);
        RuleFor(x => x.DiscountAmount)
            .LessThanOrEqualTo(100)
            .When(x => x.DiscountType == DiscountType.Percentage)
            .WithMessage("Percentage discounts cannot exceed 100.");
        RuleFor(x => x.EndAt).GreaterThan(x => x.StartAt);
        RuleFor(x => x.TotalUsagePerUser).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TotalUsage).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TotalUsagePerUser)
            .LessThanOrEqualTo(x => x.TotalUsage)
            .When(x => x.TotalUsage > 0 && x.TotalUsagePerUser > 0)
            .WithMessage("TotalUsagePerUser cannot exceed TotalUsage.");
        // Context is optional: null means the promotion applies to every product, platform, and user.
        RuleFor(x => x.Context!)
            .SetValidator(new PromotionContextWriteDTOValidator())
            .When(x => x.Context is not null);
    }
}

public sealed class PromotionUpdateDTOValidator : AbstractValidator<PromotionUpdateDTO>
{
    public PromotionUpdateDTOValidator()
    {
        RuleFor(x => x.PromoCode).NotEmpty().MaximumLength(64);
        RuleFor(x => x.DiscountType).IsInEnum();
        RuleFor(x => x.DiscountAmount).GreaterThan(0);
        RuleFor(x => x.DiscountAmount)
            .LessThanOrEqualTo(100)
            .When(x => x.DiscountType == DiscountType.Percentage)
            .WithMessage("Percentage discounts cannot exceed 100.");
        RuleFor(x => x.EndAt).GreaterThan(x => x.StartAt);
        RuleFor(x => x.TotalUsagePerUser).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TotalUsage).GreaterThanOrEqualTo(0);
        RuleFor(x => x.TotalUsagePerUser)
            .LessThanOrEqualTo(x => x.TotalUsage)
            .When(x => x.TotalUsage > 0 && x.TotalUsagePerUser > 0)
            .WithMessage("TotalUsagePerUser cannot exceed TotalUsage.");
        // Context is optional: null means the promotion applies to every product, platform, and user.
        RuleFor(x => x.Context!)
            .SetValidator(new PromotionContextWriteDTOValidator())
            .When(x => x.Context is not null);
    }
}

public sealed class PromotionContextWriteDTOValidator : AbstractValidator<PromotionContextWriteDTO>
{
    public PromotionContextWriteDTOValidator()
    {
        RuleFor(x => x.Context).IsInEnum();
        RuleFor(x => x.ContextIds).NotNull();
        RuleFor(x => x.PhoneNumbers).NotNull();
        RuleForEach(x => x.ContextIds).NotEmpty();
        RuleForEach(x => x.PhoneNumbers)
            .NotEmpty()
            .MaximumLength(32)
            .Must(number => number.Count(char.IsDigit) is >= 7 and <= 15)
            .WithMessage("Phone numbers must contain between 7 and 15 digits.");
        RuleFor(x => x.ContextIds)
            .Must(ids => ids.Distinct().Count() == ids.Length)
            .When(x => x.ContextIds is not null)
            .WithMessage("ContextIds cannot contain duplicates.");
        RuleFor(x => x.PhoneNumbers)
            .Must(numbers => numbers.Distinct(StringComparer.OrdinalIgnoreCase).Count() == numbers.Length)
            .When(x => x.PhoneNumbers is not null)
            .WithMessage("PhoneNumbers cannot contain duplicates.");
    }
}
