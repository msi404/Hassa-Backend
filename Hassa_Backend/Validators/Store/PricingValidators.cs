using FluentValidation;
using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Validators.Store;

public sealed class PricingCreateDTOValidator : AbstractValidator<PricingCreateDTO>
{
    public PricingCreateDTOValidator()
    {
        RuleFor(x => x.TotalPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.SubTotal).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ShippingCost).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DiscountAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.InstallmentPrice).GreaterThanOrEqualTo(0);
    }
}

public sealed class PricingUpdateDTOValidator : AbstractValidator<PricingUpdateDTO>
{
    public PricingUpdateDTOValidator()
    {
        RuleFor(x => x.TotalPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.SubTotal).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ShippingCost).GreaterThanOrEqualTo(0);
        RuleFor(x => x.DiscountAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.InstallmentPrice).GreaterThanOrEqualTo(0);
    }
}
