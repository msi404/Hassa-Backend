using FluentValidation;
using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Validators.Core;

public sealed class DeliveryCreateDTOValidator : AbstractValidator<DeliveryCreateDTO>
{
    public DeliveryCreateDTOValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Provider).MaximumLength(64);
        RuleFor(x => x.ExternalReference).MaximumLength(128);
        RuleFor(x => x.Notes).MaximumLength(1024);
        RuleFor(x => x)
            .Must(x => !x.DispatchedAt.HasValue || !x.DeliveredAt.HasValue ||
                       x.DeliveredAt.Value >= x.DispatchedAt.Value)
            .WithMessage("DeliveredAt must be on or after DispatchedAt.");
    }
}

public sealed class DeliveryUpdateDTOValidator : AbstractValidator<DeliveryUpdateDTO>
{
    public DeliveryUpdateDTOValidator()
    {
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Provider).MaximumLength(64);
        RuleFor(x => x.ExternalReference).MaximumLength(128);
        RuleFor(x => x.Notes).MaximumLength(1024);
        RuleFor(x => x)
            .Must(x => !x.DispatchedAt.HasValue || !x.DeliveredAt.HasValue ||
                       x.DeliveredAt.Value >= x.DispatchedAt.Value)
            .WithMessage("DeliveredAt must be on or after DispatchedAt.");
    }
}
