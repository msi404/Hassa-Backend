using FluentValidation;
using Hassa_Backend.Models.DTOs.Store;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Validators.Store;

public sealed class ProductCreateDTOValidator : AbstractValidator<ProductCreateDTO>
{
    public ProductCreateDTOValidator()
    {
        RuleFor(x => x.ApiProductId).GreaterThan(0);
        RuleFor(x => x.Currency).NotEmpty().MaximumLength(3);
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0);
        RuleFor(x => x.CardActualPrice).GreaterThanOrEqualTo(0).When(x => x.CardActualPrice.HasValue);
        RuleFor(x => x.CardCurrency).MaximumLength(10).When(x => x.CardCurrency is not null);
        RuleFor(x => x.BrandId).NotEmpty();
        RuleFor(x => x.PlatformId).NotEmpty();
        RuleFor(x => x.ImagePath).MaximumLength(2048)
            .MustBeSiteRelativeAssetPath().When(x => !string.IsNullOrWhiteSpace(x.ImagePath));
        RuleFor(x => x.ImageList)
            .MustBeSiteRelativeAssetPathList().When(x => !string.IsNullOrWhiteSpace(x.ImageList));
        RuleFor(x => x.PremiumPlanId).MaximumLength(128).When(x => x.PremiumPlanId is not null);
        RuleFor(x => x.PremiumPlanId)
            .NotEmpty()
            .When(x => x.IsSubscription && x.ProductType == ProductType.CardPremium)
            .WithMessage("A BeIN subscription product requires a premium plan ID.");
        RuleFor(x => x.CartLimit)
            .Equal(1)
            .When(x => !string.IsNullOrWhiteSpace(x.PremiumPlanId))
            .WithMessage("BeIN Connect products must have a cart limit of 1.");
        // CardsRegion is disabled for now - no longer required.
    }
}

public sealed class ProductUpdateDTOValidator : AbstractValidator<ProductUpdateDTO>
{
    public ProductUpdateDTOValidator()
    {
        RuleFor(x => x.Currency).NotEmpty().MaximumLength(3);
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0);
        RuleFor(x => x.CardActualPrice).GreaterThanOrEqualTo(0).When(x => x.CardActualPrice.HasValue);
        RuleFor(x => x.CardCurrency).MaximumLength(10).When(x => x.CardCurrency is not null);
        RuleFor(x => x.BrandId).NotEmpty();
        RuleFor(x => x.PlatformId).NotEmpty();
        RuleFor(x => x.ImagePath).MaximumLength(2048)
            .MustBeSiteRelativeAssetPath().When(x => !string.IsNullOrWhiteSpace(x.ImagePath));
        RuleFor(x => x.ImageList)
            .MustBeSiteRelativeAssetPathList().When(x => !string.IsNullOrWhiteSpace(x.ImageList));
        RuleFor(x => x.PremiumPlanId).MaximumLength(128).When(x => x.PremiumPlanId is not null);
        RuleFor(x => x.PremiumPlanId)
            .NotEmpty()
            .When(x => x.IsSubscription && x.ProductType == ProductType.CardPremium)
            .WithMessage("A BeIN subscription product requires a premium plan ID.");
        RuleFor(x => x.CartLimit)
            .Equal(1)
            .When(x => !string.IsNullOrWhiteSpace(x.PremiumPlanId))
            .WithMessage("BeIN Connect products must have a cart limit of 1.");
        // CardsRegion is disabled for now - no longer required.
    }
}
