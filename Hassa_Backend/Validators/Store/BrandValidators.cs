using FluentValidation;
using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Validators.Store;

public sealed class BrandCreateDTOValidator : AbstractValidator<BrandCreateDTO>
{
    public BrandCreateDTOValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TitleEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ImagePath).MaximumLength(512)
            .MustBeSiteRelativeAssetPath().When(x => !string.IsNullOrWhiteSpace(x.ImagePath));
    }
}

public sealed class BrandUpdateDTOValidator : AbstractValidator<BrandUpdateDTO>
{
    public BrandUpdateDTOValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TitleEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ImagePath).MaximumLength(512)
            .MustBeSiteRelativeAssetPath().When(x => !string.IsNullOrWhiteSpace(x.ImagePath));
    }
}
