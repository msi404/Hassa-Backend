using FluentValidation;
using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Validators.Store;

public sealed class ProductCreateDTOValidator : AbstractValidator<ProductCreateDTO>
{
    public ProductCreateDTOValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TitleEn).MaximumLength(200);
        RuleFor(x => x.Source).IsInEnum();
        RuleFor(x => x.ProductType).IsInEnum();
        RuleFor(x => x.CartLimit).GreaterThanOrEqualTo(0);
        RuleFor(x => x.PricingId).NotEmpty();
        RuleFor(x => x.BrandId).NotEmpty();
        RuleFor(x => x.PlatformId).NotEmpty();
        RuleFor(x => x.CardsRegionId).NotEmpty();
    }
}

public sealed class ProductUpdateDTOValidator : AbstractValidator<ProductUpdateDTO>
{
    public ProductUpdateDTOValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TitleEn).MaximumLength(200);
        RuleFor(x => x.Source).IsInEnum();
        RuleFor(x => x.ProductType).IsInEnum();
        RuleFor(x => x.CartLimit).GreaterThanOrEqualTo(0);
        RuleFor(x => x.PricingId).NotEmpty();
        RuleFor(x => x.BrandId).NotEmpty();
        RuleFor(x => x.PlatformId).NotEmpty();
        RuleFor(x => x.CardsRegionId).NotEmpty();
    }
}
