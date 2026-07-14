using FluentValidation;
using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Validators.Core;

public sealed class DeliveryCreateDTOValidator : AbstractValidator<DeliveryCreateDTO>
{
    public DeliveryCreateDTOValidator()
    {
        RuleFor(x => x.HoldId).NotEmpty().MaximumLength(200);
    }
}

public sealed class DeliveryUpdateDTOValidator : AbstractValidator<DeliveryUpdateDTO>
{
    public DeliveryUpdateDTOValidator()
    {
        RuleFor(x => x.HoldId).NotEmpty().MaximumLength(200);
    }
}
