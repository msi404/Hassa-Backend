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
            PaymentData = new QiCardTokenPaymentData { PaymentToken = request.Token },
            FinishPaymentUrl = _options.FinishPaymentUrl,
            NotificationUrl = _options.NotificationUrl
        };

        var response = await _httpClient.PostAsJsonAsync("payment", body, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("QiCard charge-token error: {Error}", content);
            throw new HttpRequestException($"QiCard returned {(int)response.StatusCode}: {content}");
        }

        var payment = JsonSerializer.Deserialize<QiCardPaymentResponse>(content);

        if (payment?.PaymentId is null)
        {
            _logger.LogError("QiCard charge-token missing paymentId: {Response}", content);
            return new InitiatePaymentResult
            {
                Status = PaymentStatus.Failed,
                RawResponse = content
            };
        }

        return new InitiatePaymentResult
        {
            ProviderReference = payment.PaymentId,
            RedirectUrl = payment.FormUrl ?? string.Empty,
            Status = MapStatus(payment.Status, payment.Canceled),
            RawResponse = content
        };
    }

    private async Task<InitiatePaymentResult> CreatePaymentAsync(QiCardCreatePaymentRequest body, CancellationToken cancellationToken)
    {
        var response = await _httpClient.PostAsJsonAsync("payment", body, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("QiCard create payment error: {Error}", content);
            throw new HttpRequestException($"QiCard returned {(int)response.StatusCode}: {content}");
        }

        var payment = JsonSerializer.Deserialize<QiCardPaymentResponse>(content);

        if (payment?.PaymentId is null || string.IsNullOrWhiteSpace(payment.FormUrl))
        {
            _logger.LogError("QiCard create payment missing paymentId/formUrl: {Response}", content);
            return new InitiatePaymentResult
            {
                Status = PaymentStatus.Failed,
                RawResponse = content
            };
        }

        return new InitiatePaymentResult
        {
            ProviderReference = payment.PaymentId,
            RedirectUrl = payment.FormUrl,
            Status = MapStatus(payment.Status, payment.Canceled),
            RawResponse = content
        };
    }

    public async Task<PaymentVerificationResult> VerifyAsync(string providerReference, CancellationToken cancellationToken = default)
    {
        var response = await _httpClient.GetAsync($"payment/{providerReference}/status", cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("QiCard status error: {Error}", content);
            throw new HttpRequestException($"QiCard returned {(int)response.StatusCode}: {content}");
        }

        var payment = JsonSerializer.Deserialize<QiCardPaymentResponse>(content);
        var (lastFour, brand) = ExtractCardInfo(content);

        return new PaymentVerificationResult
        {
            Status = MapStatus(payment?.Status, payment?.Canceled ?? false),
            ProviderReference = providerReference,
            RawResponse = content,
            CardLastFour = lastFour,
            CardBrand = brand,
            Token = payment?.PaymentToken?.Token,
            TokenType = payment?.PaymentToken?.Type,
            TokenExpiresAt = payment?.PaymentToken?.ValidTo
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

        var payload = string.IsNullOrWhiteSpace(data.RawBody)
            ? null
            : JsonSerializer.Deserialize<QiCardWebhookPayload>(data.RawBody);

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
            _logger.LogWarning("QiCard webhook signature check skipped: no QiCard:PublicKey configured.");
            return true;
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
            _ => PaymentStatus.Pending
        };
    }
}
