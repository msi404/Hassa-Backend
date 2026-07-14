using FluentValidation;
using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Validators.Core;

public sealed class OrderItemCreateDTOValidator : AbstractValidator<OrderItemCreateDTO>
{
    public OrderItemCreateDTOValidator()
    {
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.PricingId).NotEmpty();
    }
}

public sealed class OrderItemUpdateDTOValidator : AbstractValidator<OrderItemUpdateDTO>
{
    public OrderItemUpdateDTOValidator()
    {
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.PricingId).NotEmpty();
    }
}
