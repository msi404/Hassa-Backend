using FluentValidation;
using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Validators.Core;

public sealed class PaymentCreateDTOValidator : AbstractValidator<PaymentCreateDTO>
{
    public PaymentCreateDTOValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.PaymentType).IsInEnum();
        RuleFor(x => x.Gateway).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.Amount).GreaterThanOrEqualTo(0);
    }
}

public sealed class PaymentUpdateDTOValidator : AbstractValidator<PaymentUpdateDTO>
{
    public PaymentUpdateDTOValidator()
    {
        RuleFor(x => x.PaymentStatus).IsInEnum();
        RuleFor(x => x.PaymentId).MaximumLength(128);
    }
}
