using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Models.Payments.ZainCash;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Hassa_Backend.Services.Payments;

public sealed class ZainCashGateway : IPaymentGateway
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly ZainCashOptions _options;
    private readonly ILogger<ZainCashGateway> _logger;
    private readonly SemaphoreSlim _accessTokenLock = new(1, 1);
    private string? _accessToken;
    private DateTimeOffset _accessTokenExpiresAt;

    public ZainCashGateway(
        HttpClient httpClient,
        IOptions<ZainCashOptions> options,
        ILogger<ZainCashGateway> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        if (Uri.TryCreate(_options.BaseUrl, UriKind.Absolute, out var baseUri))
            _httpClient.BaseAddress = new Uri(baseUri.ToString().TrimEnd('/') + "/");
    }

    public PaymentProvider Provider => PaymentProvider.ZainCash;

    public async Task<InitiatePaymentResult> InitiateAsync(
        InitiatePaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        if (GetConfigurationError() is { } configurationError)
            return FailedInitiation(configurationError);

        int? providerStatusCode = null;
        try
        {
            var accessToken = await GetAccessTokenAsync(cancellationToken);
            var fallbackReturnUrl = string.IsNullOrWhiteSpace(request.ReturnUrl)
                ? _options.ReturnUrl
                : request.ReturnUrl;

            var initRequest = new ZainCashInitRequest
            {
                Language = NormalizeLanguage(_options.Lang),
                // Zain Cash treats externalReferenceId as an idempotency key. An order can have
                // multiple legitimate payment attempts, so the stable OrderId would make every
                // retry fail with ZC-5641 (Duplicate Transaction Exist).
                ExternalReferenceId = request.PaymentAttemptId,
                OrderId = request.OrderReference,
                ServiceType = _options.ServiceType,
                Amount = new ZainCashAmount
                {
                    Value = decimal.Round(request.Amount, 0, MidpointRounding.AwayFromZero),
                    Currency = string.IsNullOrWhiteSpace(request.Currency)
                        ? "IQD"
                        : request.Currency.ToUpperInvariant()
                },
                RedirectUrls = new ZainCashRedirectUrls
                {
                    SuccessUrl = FirstNonEmpty(_options.SuccessUrl, fallbackReturnUrl),
                    FailureUrl = FirstNonEmpty(_options.FailureUrl, fallbackReturnUrl)
                }
            };

            using var message = new HttpRequestMessage(
                HttpMethod.Post,
                "api/v2/payment-gateway/transaction/init")
            {
                Content = JsonContent.Create(initRequest, options: JsonOptions)
            };
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            using var response = await _httpClient.SendAsync(message, cancellationToken);
            providerStatusCode = (int)response.StatusCode;
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var error = ReadError(content, $"ZainCash returned HTTP {providerStatusCode}.");
                _logger.LogError(
                    "ZainCash init error: {StatusCode} {Error}",
                    providerStatusCode,
                    content);
                return FailedInitiation(error.Message, content, providerStatusCode, error.Code);
            }

            var init = JsonSerializer.Deserialize<ZainCashInitResponse>(content, JsonOptions);
            var transactionId = init?.TransactionDetails?.TransactionId;

            if (!string.IsNullOrWhiteSpace(init?.Error?.Message))
            {
                _logger.LogError("ZainCash init failed: {Error}", content);
                return FailedInitiation(
                    init.Error.Message,
                    content,
                    providerStatusCode,
                    init.Error.Name);
            }

            if (string.IsNullOrWhiteSpace(transactionId) || string.IsNullOrWhiteSpace(init?.RedirectUrl))
            {
                _logger.LogError("ZainCash init response was incomplete: {Response}", content);
                return FailedInitiation(
                    "ZainCash did not return a transaction id and redirect URL.",
                    content,
                    providerStatusCode);
            }

            return new InitiatePaymentResult
            {
                ProviderReference = transactionId,
                RedirectUrl = init.RedirectUrl,
                Status = PaymentStatus.Pending,
                RawResponse = content,
                ProviderStatusCode = providerStatusCode
            };
        }
        catch (ZainCashApiException ex)
        {
            _logger.LogError(ex, "ZainCash authentication failed.");
            return FailedInitiation(ex.Message, ex.RawResponse, ex.ProviderStatusCode, ex.ProviderErrorCode);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException)
        {
            _logger.LogError(ex, "ZainCash payment initiation failed.");
            return FailedInitiation(
                "ZainCash is temporarily unavailable. Please try again later.",
                providerStatusCode: ex is HttpRequestException httpException && httpException.StatusCode.HasValue
                    ? (int)httpException.StatusCode.Value
                    : providerStatusCode);
        }
    }

    public async Task<PaymentVerificationResult> VerifyAsync(
        string providerReference,
        CancellationToken cancellationToken = default)
    {
        var accessToken = await GetAccessTokenAsync(cancellationToken);
        var transactionId = Uri.EscapeDataString(providerReference);

        using var message = new HttpRequestMessage(
            HttpMethod.Get,
            $"api/v2/payment-gateway/transaction/inquiry/{transactionId}");
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await _httpClient.SendAsync(message, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            var error = ReadError(content, $"ZainCash returned HTTP {(int)response.StatusCode}.");
            _logger.LogError(
                "ZainCash inquiry error: {StatusCode} {Error}",
                (int)response.StatusCode,
                content);
            throw new HttpRequestException(error.Message, null, response.StatusCode);
        }

        var inquiry = JsonSerializer.Deserialize<ZainCashInquiryResponse>(content, JsonOptions)
            ?? throw new JsonException("ZainCash returned an empty inquiry response.");

        return new PaymentVerificationResult
        {
            Status = MapStatus(inquiry.Status),
            ProviderReference = inquiry.TransactionDetails?.TransactionId ?? providerReference,
            RawResponse = content
        };
    }

    public async Task<PaymentVerificationResult> HandleCallbackAsync(
        PaymentCallbackData data,
        CancellationToken cancellationToken = default)
    {
        if (!data.Query.TryGetValue("token", out var token) || string.IsNullOrWhiteSpace(token))
        {
            return new PaymentVerificationResult
            {
                Status = PaymentStatus.Failed,
                Error = "Missing ZainCash callback token."
            };
        }

        // ZainCash signs the success/failure redirect token with the merchant API key (HS256).
        var signingKey = FirstNonEmpty(_options.ApiKey, _options.CallbackSigningKey);
        if (string.IsNullOrWhiteSpace(signingKey))
        {
            return new PaymentVerificationResult
            {
                Status = PaymentStatus.Failed,
                Error = "ZainCash callback signing key is not configured."
            };
        }

        try
        {
            var handler = new JwtSecurityTokenHandler();
            var parameters = new TokenValidationParameters
            {
                ValidateIssuer = false,
                ValidateAudience = false,
                // The v2 redirect payload documented by ZainCash does not guarantee an exp claim.
                // Its signature is still mandatory; final payment state is confirmed by inquiry.
                ValidateLifetime = false,
                ValidateIssuerSigningKey = true,
                RequireSignedTokens = true,
                ClockSkew = TimeSpan.FromMinutes(2),
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey))
            };

            handler.ValidateToken(token, parameters, out var validatedToken);
            var jwt = (JwtSecurityToken)validatedToken;
            var payloadJson = jwt.Payload.SerializeToJson();

            using var document = JsonDocument.Parse(payloadJson);
            var root = document.RootElement;
            var details = root.TryGetProperty("data", out var dataElement) &&
                          dataElement.ValueKind == JsonValueKind.Object
                ? dataElement
                : root;

            // merchantReferenceId is the externalReferenceId sent at init, i.e. our Payment.Id.
            if (!Guid.TryParse(ReadString(details, "merchantReferenceId"), out var paymentId))
            {
                return new PaymentVerificationResult
                {
                    Status = PaymentStatus.Failed,
                    Error = "ZainCash callback did not contain a merchant reference."
                };
            }

            // The redirect token only identifies the payment. PaymentGatewayService confirms the
            // money state with an authenticated inquiry before applying it.
            return new PaymentVerificationResult
            {
                Status = MapStatus(ReadString(details, "currentStatus")),
                ProviderReference = ReadString(details, "transactionId") ?? string.Empty,
                PaymentAttemptId = paymentId
            };
        }
        catch (Exception ex) when (ex is SecurityTokenException or JsonException or ArgumentException)
        {
            _logger.LogError(ex, "ZainCash callback token validation failed.");
            return new PaymentVerificationResult
            {
                Status = PaymentStatus.Failed,
                Error = "Invalid ZainCash callback token."
            };
        }
    }

    private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(_accessToken) &&
            _accessTokenExpiresAt > DateTimeOffset.UtcNow.AddMinutes(1))
            return _accessToken;

        await _accessTokenLock.WaitAsync(cancellationToken);
        try
        {
            if (!string.IsNullOrWhiteSpace(_accessToken) &&
                _accessTokenExpiresAt > DateTimeOffset.UtcNow.AddMinutes(1))
                return _accessToken;

            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = _options.ClientId,
                ["client_secret"] = _options.ClientSecret,
                ["scope"] = _options.Scope
            });

            using var response = await _httpClient.PostAsync("oauth2/token", form, cancellationToken);
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                var error = ReadError(
                    content,
                    $"ZainCash authentication returned HTTP {(int)response.StatusCode}.");
                throw new ZainCashApiException(
                    error.Message,
                    content,
                    (int)response.StatusCode,
                    error.Code,
                    response.StatusCode);
            }

            var token = JsonSerializer.Deserialize<ZainCashOAuthResponse>(content, JsonOptions);
            if (string.IsNullOrWhiteSpace(token?.AccessToken))
            {
                throw new ZainCashApiException(
                    "ZainCash authentication did not return an access token.",
                    content,
                    (int)response.StatusCode,
                    null,
                    response.StatusCode);
            }

            _accessToken = token.AccessToken;
            var lifetimeSeconds = token.ExpiresIn > 0 ? token.ExpiresIn : 300;
            _accessTokenExpiresAt = DateTimeOffset.UtcNow.AddSeconds(lifetimeSeconds);
            return _accessToken;
        }
        finally
        {
            _accessTokenLock.Release();
        }
    }

    private string? GetConfigurationError()
    {
        var missing = new List<string>();
        if (_httpClient.BaseAddress is null) missing.Add("BaseUrl");
        if (string.IsNullOrWhiteSpace(_options.ClientId)) missing.Add("ClientId");
        if (string.IsNullOrWhiteSpace(_options.ClientSecret)) missing.Add("ClientSecret");
        if (string.IsNullOrWhiteSpace(_options.ServiceType)) missing.Add("ServiceType");

        var fallbackReturnUrl = _options.ReturnUrl;
        if (string.IsNullOrWhiteSpace(FirstNonEmpty(_options.SuccessUrl, fallbackReturnUrl)))
            missing.Add("SuccessUrl");
        if (string.IsNullOrWhiteSpace(FirstNonEmpty(_options.FailureUrl, fallbackReturnUrl)))
            missing.Add("FailureUrl");

        return missing.Count > 0
            ? $"ZainCash configuration is missing: {string.Join(", ", missing)}."
            : null;
    }

    private static InitiatePaymentResult FailedInitiation(
        string error,
        string rawResponse = "",
        int? providerStatusCode = null,
        string? providerErrorCode = null) => new()
    {
        Status = PaymentStatus.Failed,
        RawResponse = rawResponse,
        Error = error,
        ProviderStatusCode = providerStatusCode,
        ProviderErrorCode = providerErrorCode
    };

    private static (string Message, string? Code) ReadError(string content, string fallback)
    {
        if (string.IsNullOrWhiteSpace(content))
            return (fallback, null);

        try
        {
            using var document = JsonDocument.Parse(content);
            var root = document.RootElement;
            var code = ReadString(root, "errorCode") ?? ReadString(root, "code");
            var message = ReadString(root, "error_description")
                ?? ReadString(root, "message")
                ?? ReadString(root, "detail");

            if (root.TryGetProperty("error", out var errorElement))
            {
                if (errorElement.ValueKind == JsonValueKind.String)
                    code ??= errorElement.GetString();
                else if (errorElement.ValueKind == JsonValueKind.Object)
                {
                    code ??= ReadString(errorElement, "code") ?? ReadString(errorElement, "name");
                    message ??= ReadString(errorElement, "message") ?? ReadString(errorElement, "msg");
                }
            }

            return (string.IsNullOrWhiteSpace(message) ? fallback : message, code);
        }
        catch (JsonException)
        {
            return (content, null);
        }
    }

    private static string? ReadString(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value) || value.ValueKind == JsonValueKind.Null)
            return null;

        return value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
    }

    private static string NormalizeLanguage(string? language) => language?.Trim().ToLowerInvariant() switch
    {
        "ar" => "ar",
        "ku" => "ku",
        _ => "en"
    };

    private static string FirstNonEmpty(string? preferred, string? fallback) =>
        string.IsNullOrWhiteSpace(preferred) ? fallback ?? string.Empty : preferred;

    private static PaymentStatus MapStatus(string? status) => status?.Trim().ToUpperInvariant() switch
    {
        "SUCCESS" or "COMPLETED" or "PAID" => PaymentStatus.Paid,
        "FAILED" or "CANCEL" or "CANCELLED" or "EXPIRED" => PaymentStatus.Failed,
        "REFUNDED" or "REVERSED" => PaymentStatus.Refunded,
        _ => PaymentStatus.Pending
    };

    private sealed class ZainCashApiException(
        string message,
        string rawResponse,
        int providerStatusCode,
        string? providerErrorCode,
        HttpStatusCode statusCode)
        : HttpRequestException(message, null, statusCode)
    {
        public string RawResponse { get; } = rawResponse;
        public int ProviderStatusCode { get; } = providerStatusCode;
        public string? ProviderErrorCode { get; } = providerErrorCode;
    }
}
