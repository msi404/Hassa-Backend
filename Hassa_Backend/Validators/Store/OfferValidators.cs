using FluentValidation;
using Hassa_Backend.Models.DTOs.Store;

namespace Hassa_Backend.Validators.Store;

public sealed class CreateOfferRequestValidator : AbstractValidator<CreateOfferRequest>
{
    public CreateOfferRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.ImagePath).MaximumLength(512)
            .MustBeSiteRelativeAssetPath().When(x => !string.IsNullOrWhiteSpace(x.ImagePath));
        RuleFor(x => x.DiscountPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.StartDate).LessThanOrEqualTo(x => x.EndDate);

        RuleFor(x => x.Items)
            .NotEmpty()
            .WithMessage("An offer must contain at least one product.");

        RuleFor(x => x.Items)
            .Must(items => items.Select(i => i.ProductId).Distinct().Count() == items.Count)
            .WithMessage("Duplicate products are not allowed in an offer.")
            .When(x => x.Items is { Count: > 0 });

        RuleForEach(x => x.Items).ChildRules(item =>
            item.RuleFor(i => i.ProductId).NotEmpty());
    }
}

public sealed class UpdateOfferRequestValidator : AbstractValidator<UpdateOfferRequest>
{
    public UpdateOfferRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.ImagePath).MaximumLength(512)
            .MustBeSiteRelativeAssetPath().When(x => !string.IsNullOrWhiteSpace(x.ImagePath));
        RuleFor(x => x.DiscountPrice).GreaterThanOrEqualTo(0);
        RuleFor(x => x.StartDate).LessThanOrEqualTo(x => x.EndDate);

        RuleFor(x => x.Items)
            .NotEmpty()
            .WithMessage("An offer must contain at least one product.");

        RuleFor(x => x.Items)
            .Must(items => items.Select(i => i.ProductId).Distinct().Count() == items.Count)
            .WithMessage("Duplicate products are not allowed in an offer.")
            .When(x => x.Items is { Count: > 0 });

        RuleForEach(x => x.Items).ChildRules(item =>
            item.RuleFor(i => i.ProductId).NotEmpty());
    }
}
