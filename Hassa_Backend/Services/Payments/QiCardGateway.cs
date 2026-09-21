using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Models.Payments.QiCard;
using Microsoft.Extensions.Options;

namespace Hassa_Backend.Services.Payments;

public sealed class QiCardGateway : IPaymentGateway, ITokenizingPaymentGateway
{
    private readonly HttpClient _httpClient;
    private readonly QiCardOptions _options;
    private readonly ILogger<QiCardGateway> _logger;

    public QiCardGateway(
        HttpClient httpClient,
        IOptions<QiCardOptions> options,
        ILogger<QiCardGateway> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        _httpClient.BaseAddress = new Uri(_options.BaseUrl);
        _httpClient.DefaultRequestHeaders.Add("X-Terminal-Id", _options.TerminalId);

        var credentials = Convert.ToBase64String(
            Encoding.UTF8.GetBytes($"{_options.Username}:{_options.Password}"));
        _httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Basic", credentials);
    }

    public PaymentProvider Provider => PaymentProvider.QiCard;

    public async Task<InitiatePaymentResult> InitiateAsync(InitiatePaymentRequest request, CancellationToken cancellationToken = default)
    {
        var body = new QiCardCreatePaymentRequest
        {
            RequestId = Guid.NewGuid().ToString(),
            Amount = request.Amount,
            Currency = request.Currency,
            FinishPaymentUrl = _options.FinishPaymentUrl,
            NotificationUrl = _options.NotificationUrl,
            AppChannel = request.AppChannel,
            NeedPaymentToken = request.SavePaymentMethod,
            TokenType = request.SavePaymentMethod ? _options.DefaultTokenType : null
        };

        return await CreatePaymentAsync(body, cancellationToken);
    }

    public async Task<InitiatePaymentResult> InitiateTokenizationAsync(TokenizationRequest request, CancellationToken cancellationToken = default)
    {
        var body = new QiCardCreatePaymentRequest
        {
            RequestId = Guid.NewGuid().ToString(),
            Currency = "IQD",
            FinishPaymentUrl = string.IsNullOrWhiteSpace(request.ReturnUrl) ? _options.FinishPaymentUrl : request.ReturnUrl,
            NotificationUrl = _options.NotificationUrl,
            NeedPaymentToken = true,
            TokenType = _options.DefaultTokenType,
            NonPaymentOperation = true
        };

        return await CreatePaymentAsync(body, cancellationToken);
    }

    public async Task<InitiatePaymentResult> ChargeTokenAsync(ChargeTokenRequest request, CancellationToken cancellationToken = default)
    {
        var body = new QiCardChargeTokenRequest
        {
            RequestId = Guid.NewGuid().ToString(),
            Amount = request.Amount,
            Currency = request.Currency,
            WithoutAuthenticate = _options.AllowUnauthenticatedTokenCharges,
            PaymentData = new QiCardTokenPaymentData { PaymentToken = request.Token },
            FinishPaymentUrl = _options.FinishPaymentUrl,
            NotificationUrl = _options.NotificationUrl
        };

        var response = await _httpClient.PostAsJsonAsync("payment", body, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("QiCard charge-token error: {Error}", content);
            var error = ReadProviderError(content, $"QiCard returned HTTP {(int)response.StatusCode}.");
            return new InitiatePaymentResult
            {
                Status = PaymentStatus.Failed,
                RawResponse = content,
                Error = error.Message,
                ProviderStatusCode = (int)response.StatusCode,
                ProviderErrorCode = error.Code
            };
        }

        var payment = JsonSerializer.Deserialize<QiCardPaymentResponse>(content);

        if (payment?.PaymentId is null)
        {
            _logger.LogError("QiCard charge-token missing paymentId: {Response}", content);
            return new InitiatePaymentResult
            {
                Status = PaymentStatus.Failed,
                RawResponse = content,
                Error = "QiCard did not return a payment ID."
            };
        }

        var status = MapStatus(payment.Status, payment.Canceled);
        var failureReason = GetFailureReason(payment, status);
        if (status == PaymentStatus.Failed)
        {
            _logger.LogWarning(
                "QiCard token charge ended with status {Status}, canceled={Canceled}, resultCode={ResultCode}, resultDescription={ResultDescription}.",
                payment.Status,
                payment.Canceled,
                payment.Details?.ResultCode,
                payment.Details?.ResultDescription);
        }

        return new InitiatePaymentResult
        {
            ProviderReference = payment.PaymentId,
            // A form URL can also accompany a server-side token charge. In that mode,
            // pending payments are confirmed through status checks/webhooks, not a browser.
            // Completed or rejected charges never require the customer to open the form.
            RedirectUrl = status == PaymentStatus.Pending && !body.WithoutAuthenticate
                ? payment.FormUrl ?? string.Empty
                : string.Empty,
            Status = status,
            RawResponse = content,
            Error = failureReason,
            ProviderStatusCode = (int)response.StatusCode,
            ProviderErrorCode = status == PaymentStatus.Failed ? payment.Details?.ResultCode : null
        };
    }

    private async Task<InitiatePaymentResult> CreatePaymentAsync(QiCardCreatePaymentRequest body, CancellationToken cancellationToken)
    {
        var response = await _httpClient.PostAsJsonAsync("payment", body, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("QiCard create payment error: {Error}", content);
            var error = ReadProviderError(content, $"QiCard returned HTTP {(int)response.StatusCode}.");
            return new InitiatePaymentResult
            {
                Status = PaymentStatus.Failed,
                RawResponse = content,
                Error = error.Message,
                ProviderStatusCode = (int)response.StatusCode,
                ProviderErrorCode = error.Code
            };
        }

        var payment = JsonSerializer.Deserialize<QiCardPaymentResponse>(content);

        if (payment?.PaymentId is null || string.IsNullOrWhiteSpace(payment.FormUrl))
        {
            _logger.LogError("QiCard create payment missing paymentId/formUrl: {Response}", content);
            return new InitiatePaymentResult
            {
                Status = PaymentStatus.Failed,
                RawResponse = content,
                Error = "QiCard did not return a payment ID and form URL."
            };
        }

        var status = MapStatus(payment.Status, payment.Canceled);
        return new InitiatePaymentResult
        {
            ProviderReference = payment.PaymentId,
            RedirectUrl = payment.FormUrl,
            Status = status,
            RawResponse = content,
            Error = GetFailureReason(payment, status),
            ProviderStatusCode = (int)response.StatusCode,
            ProviderErrorCode = status == PaymentStatus.Failed ? payment.Details?.ResultCode : null
        };
    }

    public async Task<PaymentVerificationResult> VerifyAsync(string providerReference, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(providerReference) || providerReference.Length > 256)
            throw new ArgumentException("QiCard payment reference is invalid.", nameof(providerReference));

        var encodedReference = Uri.EscapeDataString(providerReference);
        var response = await _httpClient.GetAsync($"payment/{encodedReference}/status", cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("QiCard status error: {Error}", content);
            throw new HttpRequestException($"QiCard returned {(int)response.StatusCode}: {content}");
        }

        QiCardPaymentResponse? payment;
        try
        {
            payment = JsonSerializer.Deserialize<QiCardPaymentResponse>(content);
        }
        catch (JsonException)
        {
            return new PaymentVerificationResult
            {
                Status = PaymentStatus.Pending,
                ProviderReference = providerReference,
                RawResponse = content,
                Error = "QiCard returned an unreadable payment status."
            };
        }
        if (payment is null)
        {
            return new PaymentVerificationResult
            {
                Status = PaymentStatus.Pending,
                ProviderReference = providerReference,
                RawResponse = content,
                Error = "QiCard returned an unreadable payment status."
            };
        }
        var (lastFour, brand) = ExtractCardInfo(content);

        var status = MapStatus(payment.Status, payment.Canceled);
        return new PaymentVerificationResult
        {
            Status = status,
            ProviderReference = providerReference,
            RawResponse = content,
            Error = GetFailureReason(payment, status),
            ErrorCode = status == PaymentStatus.Failed
                && string.Equals(payment.Status, "EXPIRED", StringComparison.OrdinalIgnoreCase)
                    ? PaymentVerificationResult.PaymentExpiredErrorCode
                    : null,
            CardLastFour = lastFour,
            CardBrand = brand,
            Token = payment.PaymentToken?.Token,
            TokenType = payment.PaymentToken?.Type,
            TokenExpiresAt = payment.PaymentToken?.ValidTo
        };
    }

    /// <summary>
    /// Best-effort extraction of masked card info for the saved-payment-method list. QiCard's
    /// published API reference doesn't document this response field precisely, so this probes a
    /// couple of plausible locations ("details.maskedPan"/"paymentSystem", falling back to
    /// "additionalInfo") and returns nulls rather than throwing if neither is present or shaped
    /// as expected. Verify against a real sandbox response and adjust if this comes up empty.
    /// </summary>
    private static (string? LastFour, string? Brand) ExtractCardInfo(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;

            foreach (var containerName in new[] { "details", "additionalInfo" })
            {
                if (!root.TryGetProperty(containerName, out var container) || container.ValueKind != JsonValueKind.Object)
                    continue;

                string? maskedPan = TryGetString(container, "maskedPan");
                string? brand = TryGetString(container, "paymentSystem") ?? TryGetString(container, "cardBrand");

                if (string.IsNullOrWhiteSpace(maskedPan))
                    continue;

                var digitsOnly = new string(maskedPan.Where(char.IsDigit).ToArray());
                var lastFour = digitsOnly.Length >= 4 ? digitsOnly[^4..] : null;

                if (lastFour is not null)
                    return (lastFour, brand);
            }
        }
        catch (JsonException)
        {
            // Not our concern here - VerifyAsync already surfaces malformed responses elsewhere.
        }

        return (null, null);
    }

    private static string? TryGetString(JsonElement element, string propertyName)
        => element.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static (string Message, string? Code) ReadProviderError(string content, string fallback)
    {
        if (string.IsNullOrWhiteSpace(content))
            return (fallback, null);

        try
        {
            using var document = JsonDocument.Parse(content);
            var root = document.RootElement;
            if (!root.TryGetProperty("error", out var error) || error.ValueKind != JsonValueKind.Object)
                return (fallback, null);

            var description = error.TryGetProperty("description", out var descriptionElement)
                ? descriptionElement.ToString()
                : null;
            var code = error.TryGetProperty("code", out var codeElement)
                ? codeElement.ToString()
                : null;
            return (string.IsNullOrWhiteSpace(description) ? fallback : description, code);
        }
        catch (JsonException)
        {
            return (fallback, null);
        }
    }

    public async Task<PaymentVerificationResult> HandleCallbackAsync(PaymentCallbackData data, CancellationToken cancellationToken = default)
    {
        if (!VerifySignature(data))
        {
            _logger.LogWarning("QiCard webhook rejected: missing or invalid X-Signature.");
            return new PaymentVerificationResult
            {
                Status = PaymentStatus.Failed,
                Error = "Invalid webhook signature.",
                RawResponse = data.RawBody
            };
        }

        QiCardWebhookPayload? payload;
        try
        {
            payload = string.IsNullOrWhiteSpace(data.RawBody)
                ? null
                : JsonSerializer.Deserialize<QiCardWebhookPayload>(data.RawBody);
        }
        catch (JsonException)
        {
            return new PaymentVerificationResult
            {
                Status = PaymentStatus.Failed,
                Error = "Invalid QiCard webhook payload.",
                RawResponse = data.RawBody
            };
        }

        if (payload?.PaymentId is null)
        {
            return new PaymentVerificationResult
            {
                Status = PaymentStatus.Failed,
                Error = "Missing QiCard paymentId in webhook payload.",
                RawResponse = data.RawBody
            };
        }

        // The webhook's own status is not trusted directly - we re-fetch it from QiCard's
        // Get Payment Status endpoint so a forged (or merely unsigned) notification can never
        // move a payment to Paid on its own.
        return await VerifyAsync(payload.PaymentId, cancellationToken);
    }

    /// <summary>
    /// Verifies the webhook's "X-Signature" header against QiCard's RSA public key.
    /// The exact signature scheme isn't published - this assumes SHA256 + PKCS#1 v1.5 over the
    /// raw request body (the common default for this kind of RSA webhook signing) and a base64-encoded
    /// signature. Confirm this with the QiCard integration team once <see cref="QiCardOptions.PublicKey"/>
    /// is provisioned, and adjust here if they specify a different algorithm/padding.
    /// </summary>
    private bool VerifySignature(PaymentCallbackData data)
    {
        if (string.IsNullOrWhiteSpace(_options.PublicKey))
        {
            _logger.LogError("QiCard webhook rejected because QiCard:PublicKey is not configured.");
            return false;
        }

        if (!data.Headers.TryGetValue("X-Signature", out var signatureHeader) || string.IsNullOrWhiteSpace(signatureHeader))
            return false;

        try
        {
            using var rsa = RSA.Create();
            rsa.ImportFromPem(_options.PublicKey);

            var bodyBytes = Encoding.UTF8.GetBytes(data.RawBody);
            var signatureBytes = Convert.FromBase64String(signatureHeader);

            return rsa.VerifyData(bodyBytes, signatureBytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "QiCard webhook signature verification threw.");
            return false;
        }
    }

    private static PaymentStatus MapStatus(string? status, bool canceled)
    {
        if (canceled)
            return PaymentStatus.Failed;

        return status?.ToUpperInvariant() switch
        {
            "SUCCESS" => PaymentStatus.Paid,
            "FAILED" => PaymentStatus.Failed,
            "AUTHENTICATION_FAILED" => PaymentStatus.Failed,
            "EXPIRED" => PaymentStatus.Failed,
            _ => PaymentStatus.Pending
        };
    }

    private static string? GetFailureReason(QiCardPaymentResponse payment, PaymentStatus status)
    {
        if (status != PaymentStatus.Failed)
            return null;

        if (!string.IsNullOrWhiteSpace(payment.Details?.ResultDescription))
            return payment.Details.ResultDescription;

        if (payment.Canceled)
            return "QiCard payment was canceled.";

        return payment.Status?.ToUpperInvariant() switch
        {
            "AUTHENTICATION_FAILED" => "QiCard cardholder authentication failed.",
            "EXPIRED" => "QiCard payment expired.",
            "FAILED" => "QiCard declined the payment.",
            _ => "QiCard returned a failed payment state."
        };
    }
}
