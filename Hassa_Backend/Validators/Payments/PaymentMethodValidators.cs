using FluentValidation;
using Hassa_Backend.Models.Payments;

namespace Hassa_Backend.Validators.Payments;

public sealed class TokenizeRequestDtoValidator : AbstractValidator<TokenizeRequestDto>
{
    public TokenizeRequestDtoValidator()
    {
        RuleFor(x => x.Provider).IsInEnum();
        RuleFor(x => x.ReturnUrl)
            .NotEmpty()
            .MaximumLength(2048)
            .Must(BeHttpUrl)
            .WithMessage("Return URL must be an absolute HTTP or HTTPS URL.");
    }

    private static bool BeHttpUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
