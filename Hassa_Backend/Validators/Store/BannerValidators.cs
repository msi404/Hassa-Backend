using FluentValidation;
using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Validators.Store;

public sealed class BannerCreateDTOValidator : AbstractValidator<BannerCreateDTO>
{
    public BannerCreateDTOValidator()
    {
        RuleFor(banner => banner.Title).NotEmpty().MaximumLength(200);
        RuleFor(banner => banner.TitleEn).NotEmpty().MaximumLength(200);
        RuleFor(banner => banner.Description).NotEmpty().MaximumLength(1000);
        RuleFor(banner => banner.DescriptionEn).NotEmpty().MaximumLength(1000);
        RuleFor(banner => banner.ImagePath).NotEmpty().MaximumLength(512).MustBeSiteRelativeAssetPath();
        RuleFor(banner => banner.ImageMobilePath).MaximumLength(512)
            .MustBeSiteRelativeAssetPath().When(banner => !string.IsNullOrWhiteSpace(banner.ImageMobilePath));
        RuleFor(banner => banner.Location).IsInEnum();
    }
}

public sealed class BannerUpdateDTOValidator : AbstractValidator<BannerUpdateDTO>
{
    public BannerUpdateDTOValidator()
    {
        RuleFor(banner => banner.Title).NotEmpty().MaximumLength(200);
        RuleFor(banner => banner.TitleEn).NotEmpty().MaximumLength(200);
        RuleFor(banner => banner.Description).NotEmpty().MaximumLength(1000);
        RuleFor(banner => banner.DescriptionEn).NotEmpty().MaximumLength(1000);
        RuleFor(banner => banner.ImagePath).NotEmpty().MaximumLength(512).MustBeSiteRelativeAssetPath();
        RuleFor(banner => banner.ImageMobilePath).MaximumLength(512)
            .MustBeSiteRelativeAssetPath().When(banner => !string.IsNullOrWhiteSpace(banner.ImageMobilePath));
        RuleFor(banner => banner.Location).IsInEnum();
    }
}
