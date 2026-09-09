using FluentValidation;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Core;

namespace Hassa_Backend.Validators.Core;

public sealed class CheckoutRequestValidator : AbstractValidator<CheckoutRequest>
{
    public CheckoutRequestValidator()
    {
        RuleFor(x => x.Provider).IsInEnum();
        RuleFor(x => x.DeliveryAddressId)
            .Must(id => !id.HasValue || id.Value != Guid.Empty)
            .WithMessage("Delivery address ID must be a valid non-empty ID when provided.");
        RuleFor(x => x.Comments).MaximumLength(1024);
        RuleFor(x => x.PromoCode).MaximumLength(64);
    }
}

public sealed class InstantCheckoutRequestValidator : AbstractValidator<InstantCheckoutRequest>
{
    public InstantCheckoutRequestValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.Provider).IsInEnum();
        RuleFor(x => x.DeliveryAddressId)
            .Must(id => !id.HasValue || id.Value != Guid.Empty)
            .WithMessage("Delivery address ID must be a valid non-empty ID when provided.");
        RuleFor(x => x.Comments).MaximumLength(1024);
        RuleFor(x => x.PromoCode).MaximumLength(64);
        RuleFor(x => x.DeliveryInformation!)
            .SetValidator(new DeliveryInformationRequestValidator())
            .When(x => x.DeliveryInformation is not null);
    }
}

public sealed class PromotionPreviewRequestValidator : AbstractValidator<PromotionPreviewRequest>
{
    public PromotionPreviewRequestValidator()
    {
        RuleFor(x => x.PromoCode).NotEmpty().MaximumLength(64);
    }
}

public sealed class DeliveryInformationRequestValidator : AbstractValidator<DeliveryInformationRequest>
{
    public DeliveryInformationRequestValidator()
    {
        RuleFor(x => x.RecipientName)
            .NotEmpty()
            .MaximumLength(150);

        RuleFor(x => x.PhoneNumber)
            .NotEmpty()
            .Must(phone => IraqiPhoneNumber.Normalize(phone) is not null)
            .WithMessage("Phone number must be a valid Iraqi mobile number.");

        RuleFor(x => x.AdditionalPhoneNumber)
            .Must(phone => string.IsNullOrWhiteSpace(phone) || IraqiPhoneNumber.Normalize(phone) is not null)
            .WithMessage("Additional phone number must be a valid Iraqi mobile number.");

        RuleFor(x => x.PreferredDeliveryTime)
            .NotNull()
            .IsInEnum();

        RuleFor(x => x.Note).MaximumLength(500);
    }
}
