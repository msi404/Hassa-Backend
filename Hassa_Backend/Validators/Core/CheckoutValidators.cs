using FluentValidation;
using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Validators.Core;

public sealed class CheckoutRequestValidator : AbstractValidator<CheckoutRequest>
{
    public CheckoutRequestValidator()
    {
        RuleFor(x => x.Provider).IsInEnum();
        RuleFor(x => x.Comments).MaximumLength(1024);
    }
}
