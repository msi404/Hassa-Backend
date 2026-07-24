using FluentValidation;
using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Validators.Core;

public sealed class AddCartItemDTOValidator : AbstractValidator<AddCartItemDTO>
{
    public AddCartItemDTOValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
    }
}

public sealed class UpdateCartItemDTOValidator : AbstractValidator<UpdateCartItemDTO>
{
    public UpdateCartItemDTOValidator()
    {
        RuleFor(x => x.Quantity).GreaterThanOrEqualTo(0);
    }
}
