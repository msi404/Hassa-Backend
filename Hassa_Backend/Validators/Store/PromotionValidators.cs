using FluentValidation;
using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Validators.Store;

public sealed class PromotionCreateDTOValidator : AbstractValidator<PromotionCreateDTO>
{
    public PromotionCreateDTOValidator()
    {
        RuleFor(x => x.PromoCode).NotEmpty().MaximumLength(100);
        RuleFor(x => x.DiscountType).IsInEnum();
        RuleFor(x => x.DiscountAmount).GreaterThan(0);
    }
}

public sealed class PromotionUpdateDTOValidator : AbstractValidator<PromotionUpdateDTO>
{
    public PromotionUpdateDTOValidator()
    {
        RuleFor(x => x.PromoCode).NotEmpty().MaximumLength(100);
        RuleFor(x => x.DiscountType).IsInEnum();
        RuleFor(x => x.DiscountAmount).GreaterThan(0);
    }
}
