using FluentValidation;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Models.Payments.QiCard;
using Microsoft.Extensions.Options;

namespace Hassa_Backend.Validators.Payments;

public sealed class TokenizeRequestDtoValidator : AbstractValidator<TokenizeRequestDto>
{
    private readonly string? _trustedHost;

    public TokenizeRequestDtoValidator(IOptions<QiCardOptions> qiCardOptions)
    {
        // The app's own frontend host, taken from the same config the gateway already falls
        // back to when no ReturnUrl is supplied - nothing new for the frontend to send or know
        // about, since it already points its ReturnUrl at this exact origin.
        _trustedHost = Uri.TryCreate(qiCardOptions.Value.FinishPaymentUrl, UriKind.Absolute, out var configured)
            ? configured.Host
            : null;

        RuleFor(x => x.Provider).IsInEnum();
        RuleFor(x => x.ReturnUrl)
            .NotEmpty()
            .MaximumLength(2048)
            .Must(BeAllowedReturnUrl)
            .WithMessage("Return URL must be an absolute HTTP or HTTPS URL pointing at this app's own frontend.");
    }

    // Loopback (local frontend dev servers, any port) or the app's own configured frontend host
    // only - anything else would hand back a QiCard-hosted redirect to an arbitrary external
    // site once the tokenization flow completes (M-19, open redirect / phishing chain).
    private bool BeAllowedReturnUrl(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
            return false;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            return false;

        return uri.IsLoopback ||
               (_trustedHost is not null && string.Equals(uri.Host, _trustedHost, StringComparison.OrdinalIgnoreCase));
    }
}
