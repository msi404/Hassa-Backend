using FluentValidation;
using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Validators.Core;

public sealed class OrderCreateDTOValidator : AbstractValidator<OrderCreateDTO>
{
    public OrderCreateDTOValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Currency).NotEmpty().Length(3);
    }
}

public sealed class OrderUpdateDTOValidator : AbstractValidator<OrderUpdateDTO>
{
    public OrderUpdateDTOValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.PaymentStatus).IsInEnum();
        RuleFor(x => x.ExternalReference).MaximumLength(128);
    }
}
