using FluentValidation;
using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Validators.Store;

public sealed class PlatformTypeCreateDTOValidator : AbstractValidator<PlatformTypeCreateDTO>
{
    public PlatformTypeCreateDTOValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ImagePath).MaximumLength(512);
    }
}

public sealed class PlatformTypeUpdateDTOValidator : AbstractValidator<PlatformTypeUpdateDTO>
{
    public PlatformTypeUpdateDTOValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ImagePath).MaximumLength(512);
    }
}
