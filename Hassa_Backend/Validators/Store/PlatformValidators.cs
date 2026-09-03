using FluentValidation;
using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Validators.Store;

public sealed class PlatformCreateDTOValidator : AbstractValidator<PlatformCreateDTO>
{
    public PlatformCreateDTOValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Color1).MaximumLength(16);
        RuleFor(x => x.Color2).MaximumLength(16);
        RuleFor(x => x.PlatformApiId).MaximumLength(64);
        RuleFor(x => x.ImagePath).MaximumLength(512)
            .MustBeSiteRelativeAssetPath().When(x => !string.IsNullOrWhiteSpace(x.ImagePath));
    }
}

public sealed class PlatformUpdateDTOValidator : AbstractValidator<PlatformUpdateDTO>
{
    public PlatformUpdateDTOValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Color1).MaximumLength(16);
        RuleFor(x => x.Color2).MaximumLength(16);
        RuleFor(x => x.PlatformApiId).MaximumLength(64);
        RuleFor(x => x.ImagePath).MaximumLength(512)
            .MustBeSiteRelativeAssetPath().When(x => !string.IsNullOrWhiteSpace(x.ImagePath));
    }
}
