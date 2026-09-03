using FluentValidation;
using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Validators.Store;

public sealed class CardRegionCreateDTOValidator : AbstractValidator<CardRegionCreateDTO>
{
    public CardRegionCreateDTOValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ImagePath).MaximumLength(512)
            .MustBeSiteRelativeAssetPath().When(x => !string.IsNullOrWhiteSpace(x.ImagePath));
    }
}

public sealed class CardRegionUpdateDTOValidator : AbstractValidator<CardRegionUpdateDTO>
{
    public CardRegionUpdateDTOValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NameEn).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ImagePath).MaximumLength(512)
            .MustBeSiteRelativeAssetPath().When(x => !string.IsNullOrWhiteSpace(x.ImagePath));
    }
}
