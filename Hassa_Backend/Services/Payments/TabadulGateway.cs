using System.Globalization;
using System.Text.Json;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Models.Payments.Tabadul;
using Microsoft.Extensions.Options;

namespace Hassa_Backend.Services.Payments;

public sealed class TabadulGateway : IPaymentGateway
{
    // EPG mixes casing across endpoints (formUrl on register.do, OrderStatus on
    // getOrderStatus.do), so bind case-insensitively rather than per-property.
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly TabadulOptions _options;
    private readonly ILogger<TabadulGateway> _logger;

    public TabadulGateway(
        HttpClient httpClient,
        IOptions<TabadulOptions> options,
        ILogger<TabadulGateway> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        _httpClient.BaseAddress = new Uri(_options.BaseUrl);
    }

    public PaymentProvider Provider => PaymentProvider.Tabadul;

    public async Task<InitiatePaymentResult> InitiateAsync(InitiatePaymentRequest request, CancellationToken cancellationToken = default)
    {
        var returnUrl = string.IsNullOrWhiteSpace(request.ReturnUrl)
            ? _options.ReturnUrl
            : request.ReturnUrl;

        var form = new Dictionary<string, string>
        {
            ["userName"] = _options.Username,
            ["password"] = _options.Password,
            ["orderNumber"] = request.OrderReference,
            // Spec: "Order amount in the minor denomination (for example, cents)." The exponent
            // EPG uses for IQD is a gateway-side setting, so the scale is configurable.
            ["amount"] = ((long)decimal.Round(request.Amount * _options.AmountMultiplier)).ToString(CultureInfo.InvariantCulture),
            ["currency"] = _options.Currency,
            ["returnUrl"] = returnUrl
        };

        var response = await PostAsync("register.do", form, cancellationToken);
        var content = response.Content;

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Tabadul register.do returned HTTP {StatusCode}: {Response}", response.StatusCode, content);
            return new InitiatePaymentResult
            {
                Status = PaymentStatus.Failed,
                RawResponse = content,
                Error = $"Tabadul returned HTTP {response.StatusCode}.",
                ProviderStatusCode = response.StatusCode
            };
        }

        var registration = Deserialize<TabadulRegisterResponse>(content);

        if (registration is null
            || HasError(registration.ErrorCode)
            || string.IsNullOrWhiteSpace(registration.OrderId)
            || string.IsNullOrWhiteSpace(registration.FormUrl))
        {
            _logger.LogError("Tabadul register.do failed: {Response}", content);
            return new InitiatePaymentResult
            {
                Status = PaymentStatus.Failed,
                RawResponse = content,
                Error = registration?.ErrorMessage is { Length: > 0 } message
                    ? $"Tabadul error {registration.ErrorCode}: {message}"
                    : "Tabadul did not return a payment URL.",
                ProviderStatusCode = response.StatusCode,
                ProviderErrorCode = registration?.ErrorCode
            };
        }

        return new InitiatePaymentResult
        {
            ProviderReference = registration.OrderId,
            RedirectUrl = registration.FormUrl,
            Status = PaymentStatus.Pending,
            RawResponse = content,
            ProviderStatusCode = response.StatusCode
        };
    }

    public async Task<PaymentVerificationResult> VerifyAsync(string providerReference, CancellationToken cancellationToken = default)
    {
        var form = new Dictionary<string, string>
        {
            ["userName"] = _options.Username,
            ["password"] = _options.Password,
            ["orderId"] = providerReference
        };

        var response = await PostAsync("getOrderStatus.do", form, cancellationToken);
        var content = response.Content;

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Tabadul getOrderStatus.do returned HTTP {StatusCode}: {Response}", response.StatusCode, content);
            return new PaymentVerificationResult
            {
                Status = PaymentStatus.Failed,
                ProviderReference = providerReference,
                RawResponse = content,
                Error = $"Tabadul returned HTTP {response.StatusCode}."
            };
        }

        var status = Deserialize<TabadulOrderStatusResponse>(content);

        if (status is null || HasError(status.ErrorCode))
        {
            _logger.LogError("Tabadul getOrderStatus.do failed: {Response}", content);
            return new PaymentVerificationResult
            {
                Status = PaymentStatus.Failed,
                ProviderReference = providerReference,
                RawResponse = content,
                Error = status?.ErrorMessage ?? "Tabadul returned an unreadable order status."
            };
        }

        return new PaymentVerificationResult
        {
            Status = MapStatus(status.OrderStatus),
            ProviderReference = providerReference,
            RawResponse = content
        };
    }

    public async Task<PaymentVerificationResult> HandleCallbackAsync(PaymentCallbackData data, CancellationToken cancellationToken = default)
    {
        // EPG redirects the customer back with the order id on the query string;
        // deployments differ on whether it is called orderId or mdOrder.
        var orderId = ReadQuery(data.Query, "orderId") ?? ReadQuery(data.Query, "mdOrder");

        if (string.IsNullOrWhiteSpace(orderId))
        {
            return new PaymentVerificationResult
            {
                Status = PaymentStatus.Failed,
                Error = "Missing Tabadul orderId in callback.",
                RawResponse = data.RawBody
            };
        }

        return await VerifyAsync(orderId, cancellationToken);
    }

    private async Task<TabadulHttpResponse> PostAsync(
        string path,
        IDictionary<string, string> form,
        CancellationToken cancellationToken)
    {
        var response = await _httpClient.PostAsync(path, new FormUrlEncodedContent(form), cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        return new TabadulHttpResponse(content, (int)response.StatusCode, response.IsSuccessStatusCode);
    }

    private T? Deserialize<T>(string content) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(content, SerializerOptions);
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "Tabadul returned an unparseable response: {Response}", content);
            return null;
        }
    }

    private static string? ReadQuery(IDictionary<string, string> query, string key)
    {
        // Treat a present-but-blank value as absent so the caller's fallback still applies.
        var value = query.FirstOrDefault(entry => string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase)).Value;
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    /// EPG OrderStatus values: 0 registered but not paid, 1 approved (one-phase) or held
    /// (two-phase), 2 deposited, 3 authorization reversed, 4 refunded, 6 authorization declined.
    /// register.do registers a one-phase payment, so 1 means the money is captured, not pending.
    private static PaymentStatus MapStatus(int? orderStatus) => orderStatus switch
    {
        1 or 2 => PaymentStatus.Paid,
        4 => PaymentStatus.Refunded,
        3 or 6 => PaymentStatus.Failed,
        _ => PaymentStatus.Pending
    };

    /// EPG signals success with errorCode "0" or by omitting it entirely.
    private static bool HasError(string? errorCode) =>
        !string.IsNullOrWhiteSpace(errorCode) && errorCode != "0";

    private sealed record TabadulHttpResponse(string Content, int StatusCode, bool IsSuccessStatusCode);
}
