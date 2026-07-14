using FluentValidation;
using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Validators.Core;

public sealed class PaymentCreateDTOValidator : AbstractValidator<PaymentCreateDTO>
{
    public PaymentCreateDTOValidator()
    {
        RuleFor(x => x.PaymentType).IsInEnum();
        RuleFor(x => x.PaymentStatus).IsInEnum();
        RuleFor(x => x.Gateway).NotEmpty().MaximumLength(200);
    }
}

public sealed class PaymentUpdateDTOValidator : AbstractValidator<PaymentUpdateDTO>
{
    public PaymentUpdateDTOValidator()
    {
        RuleFor(x => x.PaymentType).IsInEnum();
        RuleFor(x => x.PaymentStatus).IsInEnum();
        RuleFor(x => x.Gateway).NotEmpty().MaximumLength(200);
    }
}
