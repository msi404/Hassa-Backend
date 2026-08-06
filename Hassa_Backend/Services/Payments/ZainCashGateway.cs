using System.IdentityModel.Tokens.Jwt;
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
    private readonly HttpClient _httpClient;
    private readonly ZainCashOptions _options;
    private readonly ILogger<ZainCashGateway> _logger;

    public ZainCashGateway(
        HttpClient httpClient,
        IOptions<ZainCashOptions> options,
        ILogger<ZainCashGateway> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        _httpClient.BaseAddress = new Uri(_options.BaseUrl);
    }

    public PaymentProvider Provider => PaymentProvider.ZainCash;

    public async Task<InitiatePaymentResult> InitiateAsync(InitiatePaymentRequest request, CancellationToken cancellationToken = default)
    {
        if (GetConfigurationError() is { } configurationError)
            return FailedInitiation(configurationError);

        int? providerStatusCode = null;
        try
        {
            var returnUrl = string.IsNullOrWhiteSpace(request.ReturnUrl)
                ? _options.ReturnUrl
                : request.ReturnUrl;
            var token = CreateToken(new Dictionary<string, object>
            {
                ["amount"] = (long)decimal.Round(request.Amount),
                ["serviceType"] = _options.ServiceType,
                ["msisdn"] = _options.Msisdn,
                ["orderId"] = request.OrderReference,
                ["redirectUrl"] = returnUrl
            });

            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["token"] = token,
                ["merchantId"] = _options.MerchantId,
                ["lang"] = _options.Lang
            });

            var response = await _httpClient.PostAsync("transaction/init", form, cancellationToken);
            providerStatusCode = (int)response.StatusCode;
            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("ZainCash init error: {StatusCode} {Error}", (int)response.StatusCode, content);
                return FailedInitiation(
                    $"ZainCash returned HTTP {providerStatusCode}.",
                    content,
                    providerStatusCode);
            }

            var init = JsonSerializer.Deserialize<ZainCashInitResponse>(content);

            if (init?.Id is null)
            {
                var message = init?.Err?.Msg ?? "ZainCash did not return a transaction id.";
                _logger.LogError("ZainCash init failed: {Error}", content);
                return FailedInitiation(message, content, providerStatusCode);
            }

            return new InitiatePaymentResult
            {
                ProviderReference = init.Id,
                RedirectUrl = new Uri(_httpClient.BaseAddress!, $"transaction/pay?id={init.Id}").ToString(),
                Status = PaymentStatus.Pending,
                RawResponse = content,
                ProviderStatusCode = providerStatusCode
            };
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

    public async Task<PaymentVerificationResult> VerifyAsync(string providerReference, CancellationToken cancellationToken = default)
    {
        var token = CreateToken(new Dictionary<string, object>
        {
            ["id"] = providerReference,
            ["msisdn"] = _options.Msisdn
        });

        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["token"] = token,
            ["merchantId"] = _options.MerchantId
        });

        var response = await _httpClient.PostAsync("transaction/get", form, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("ZainCash get error: {Error}", content);
            throw new HttpRequestException($"ZainCash returned {(int)response.StatusCode}: {content}");
        }

        var status = ReadJsonProperty(content, "status");

        return new PaymentVerificationResult
        {
            Status = MapStatus(status),
            ProviderReference = providerReference,
            RawResponse = content
        };
    }

    public Task<PaymentVerificationResult> HandleCallbackAsync(PaymentCallbackData data, CancellationToken cancellationToken = default)
    {
        if (!data.Query.TryGetValue("token", out var token) || string.IsNullOrWhiteSpace(token))
        {
            return Task.FromResult(new PaymentVerificationResult
            {
                Status = PaymentStatus.Failed,
                Error = "Missing ZainCash callback token."
            });
        }

        try
        {
            var handler = new JwtSecurityTokenHandler();
            var parameters = new TokenValidationParameters
            {
                ValidateIssuer = false,
                ValidateAudience = false,
                ValidateLifetime = false,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Secret))
            };

            var principal = handler.ValidateToken(token, parameters, out _);
            var status = principal.FindFirst("status")?.Value;
            var reference = principal.FindFirst("id")?.Value ?? string.Empty;

            return Task.FromResult(new PaymentVerificationResult
            {
                Status = MapStatus(status),
                ProviderReference = reference,
                RawResponse = token
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ZainCash callback token validation failed.");
            return Task.FromResult(new PaymentVerificationResult
            {
                Status = PaymentStatus.Failed,
                Error = "Invalid ZainCash callback token."
            });
        }
    }

    private string CreateToken(IDictionary<string, object> claims)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Secret));
        var now = DateTime.UtcNow;
        var descriptor = new SecurityTokenDescriptor
        {
            Claims = claims,
            IssuedAt = now,
            Expires = now.AddHours(4),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        };

        var handler = new JwtSecurityTokenHandler();
        var token = handler.CreateToken(descriptor);
        return handler.WriteToken(token);
    }

    private string? GetConfigurationError()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(_options.MerchantId)) missing.Add("MerchantId");
        if (string.IsNullOrWhiteSpace(_options.Msisdn)) missing.Add("Msisdn");
        if (string.IsNullOrWhiteSpace(_options.ReturnUrl)) missing.Add("ReturnUrl");
        if (Encoding.UTF8.GetByteCount(_options.Secret) < 32) missing.Add("Secret");

        if (missing.Count > 0)
            return $"ZainCash configuration is missing: {string.Join(", ", missing)}.";

        return null;
    }

    private static InitiatePaymentResult FailedInitiation(
        string error,
        string rawResponse = "",
        int? providerStatusCode = null) => new()
    {
        Status = PaymentStatus.Failed,
        RawResponse = rawResponse,
        Error = error,
        ProviderStatusCode = providerStatusCode
    };

    private static string? ReadJsonProperty(string json, string property)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.TryGetProperty(property, out var value)
            ? value.ToString()
            : null;
    }

    private static PaymentStatus MapStatus(string? status) => status?.ToLowerInvariant() switch
    {
        "completed" => PaymentStatus.Paid,
        "failed" => PaymentStatus.Failed,
        "cancel" => PaymentStatus.Failed,
        _ => PaymentStatus.Pending
    };
}
