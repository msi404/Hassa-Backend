using FluentValidation;
using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Validators.Core;

public sealed class CheckoutRequestValidator : AbstractValidator<CheckoutRequest>
{
    public CheckoutRequestValidator()
    {
        RuleFor(x => x.Provider).IsInEnum();
        RuleFor(x => x.DeliveryAddressId).NotEmpty();
        RuleFor(x => x.Comments).MaximumLength(1024);
        RuleFor(x => x.PromoCode).MaximumLength(64);
    }
}

public sealed class PromotionPreviewRequestValidator : AbstractValidator<PromotionPreviewRequest>
{
    public PromotionPreviewRequestValidator()
    {
        RuleFor(x => x.PromoCode).NotEmpty().MaximumLength(64);
    }
}
