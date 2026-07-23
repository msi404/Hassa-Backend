using FluentValidation;
using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Validators.Store;

public sealed class PlatformCreateDTOValidator : AbstractValidator<PlatformCreateDTO>
{
    public PlatformCreateDTOValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
    }
}

public sealed class PlatformUpdateDTOValidator : AbstractValidator<PlatformUpdateDTO>
{
    public PlatformUpdateDTOValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
    }
}
