using System.Globalization;
using System.Text.Json;
using Hassa_Backend.Exceptions;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.Payments;
using Hassa_Backend.Models.Payments.Tabadul;
using Microsoft.Extensions.Options;

namespace Hassa_Backend.Services.Payments;

public sealed class TabadulGateway : IPaymentGateway, ITokenizingPaymentGateway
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

    public Task<InitiatePaymentResult> InitiateAsync(InitiatePaymentRequest request, CancellationToken cancellationToken = default)
    {
        if (request.SavePaymentMethod)
            RequireUserId(request.UserId);

        var returnUrl = string.IsNullOrWhiteSpace(request.ReturnUrl)
            ? _options.ReturnUrl
            : request.ReturnUrl;

        return RegisterOrderAsync(request.OrderReference, request.Amount, returnUrl,
            request.SavePaymentMethod ? request.UserId : null, bindingId: null, cancellationToken);
    }

    public Task<InitiatePaymentResult> InitiateTokenizationAsync(TokenizationRequest request, CancellationToken cancellationToken = default)
        => throw new NotSupportedException(
            "Save your Tabadul card during checkout to use it for future purchases.");

    public Task<InitiatePaymentResult> ChargeTokenAsync(ChargeTokenRequest request, CancellationToken cancellationToken = default)
    {
        RequireUserId(request.UserId);
        if (string.IsNullOrWhiteSpace(request.Token))
            throw new BadRequestException("A saved Tabadul binding is required.");

        // Per the doc, an order with a bindingId is still redirected to a hosted page where only
        // the CVC must be entered - this is not a silent server-side charge like QiCard's.
        return RegisterOrderAsync(request.OrderReference, request.Amount, _options.ReturnUrl, request.UserId, request.Token, cancellationToken);
    }

    private async Task<InitiatePaymentResult> RegisterOrderAsync(
        string orderReference,
        decimal amount,
        string returnUrl,
        Guid? userId,
        string? bindingId,
        CancellationToken cancellationToken)
    {
        var form = new Dictionary<string, string>
        {
            ["userName"] = _options.Username,
            ["password"] = _options.Password,
            ["orderNumber"] = orderReference,
            // Spec: "Order amount in the minor denomination (for example, cents)." The exponent
            // EPG uses for IQD is a gateway-side setting, so the scale is configurable.
            ["amount"] = ((long)decimal.Round(amount * _options.AmountMultiplier)).ToString(CultureInfo.InvariantCulture),
            ["currency"] = _options.Currency,
            ["returnUrl"] = returnUrl
        };

        // Associate a binding with the user only when saving a new card or using a saved one.
        if (userId.HasValue)
            form["clientId"] = userId.Value.ToString();

        if (!string.IsNullOrWhiteSpace(bindingId))
            form["bindingId"] = bindingId;

        var response = await PostAsync("register.do", form, cancellationToken);
        var content = response.Content;

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Tabadul register.do returned HTTP {StatusCode}.", response.StatusCode);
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
            _logger.LogError("Tabadul register.do failed with code {ErrorCode}.", registration?.ErrorCode);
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
            _logger.LogError("Tabadul getOrderStatus.do returned HTTP {StatusCode} for order {OrderId}.",
                response.StatusCode, providerReference);
            return new PaymentVerificationResult
            {
                Status = PaymentStatus.Pending,
                ProviderReference = providerReference,
                RawResponse = content,
                Error = $"Tabadul returned HTTP {response.StatusCode}."
            };
        }

        var status = Deserialize<TabadulOrderStatusResponse>(content);

        if (status is null || HasError(status.ErrorCode))
        {
            _logger.LogError("Tabadul getOrderStatus.do failed with code {ErrorCode} for order {OrderId}.",
                status?.ErrorCode, providerReference);
            return new PaymentVerificationResult
            {
                Status = PaymentStatus.Pending,
                ProviderReference = providerReference,
                RawResponse = content,
                Error = status?.ErrorMessage ?? "Tabadul returned an unreadable order status."
            };
        }

        if (status.OrderStatus is null or < 0 or > 8)
        {
            _logger.LogWarning("Tabadul returned missing or unsupported OrderStatus {OrderStatus} for order {OrderId}.",
                status.OrderStatus, providerReference);
            return new PaymentVerificationResult
            {
                Status = PaymentStatus.Pending,
                ProviderReference = providerReference,
                RawResponse = content,
                Error = "Tabadul returned a missing or unsupported order status."
            };
        }

        var mappedStatus = MapStatus(status.OrderStatus);
        _logger.LogInformation("Tabadul verification for order {OrderId}: OrderStatus {OrderStatus}, mapped status {PaymentStatus}.",
            providerReference, status.OrderStatus, mappedStatus);
        TabadulOrderStatusResponse? bindingStatus = null;
        if (mappedStatus == PaymentStatus.Paid)
        {
            bindingStatus = ReadBindingId(status) is not null
                ? status
                : await TryFetchBindingAsync(providerReference, cancellationToken);
        }
        var bindingId = bindingStatus is null ? null : ReadBindingId(bindingStatus);
        var card = bindingStatus?.CardAuthInfo ?? status.CardAuthInfo;

        return new PaymentVerificationResult
        {
            Status = mappedStatus,
            ProviderReference = providerReference,
            RawResponse = content,
            Token = bindingId,
            TokenType = bindingId is null ? null : "binding",
            CardLastFour = mappedStatus == PaymentStatus.Paid
                ? ReadLastFour(card?.MaskedPan ?? card?.Pan ?? bindingStatus?.Pan ?? status.Pan)
                : null,
            CardBrand = mappedStatus == PaymentStatus.Paid ? card?.PaymentSystem : null
        };
    }

    /// Best-effort capture through the existing extended-status fallback. A lookup failure must
    /// not turn a successful payment into a failure; pending card setup can be verified again.
    private async Task<TabadulOrderStatusExtendedResponse?> TryFetchBindingAsync(string orderId, CancellationToken cancellationToken)
    {
        try
        {
            var form = new Dictionary<string, string>
            {
                ["userName"] = _options.Username,
                ["password"] = _options.Password,
                ["orderId"] = orderId
            };

            var response = await PostAsync("getOrderStatusExtended.do", form, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Tabadul getOrderStatusExtended.do returned HTTP {StatusCode}, skipping binding capture.", response.StatusCode);
                return null;
            }

            var extended = Deserialize<TabadulOrderStatusExtendedResponse>(response.Content);
            if (extended is null || HasError(extended.ErrorCode)
                || (extended.OrderStatus.HasValue && MapStatus(extended.OrderStatus) != PaymentStatus.Paid)
                || ReadBindingId(extended) is null)
                return null;

            return extended;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Tabadul binding capture threw for order {OrderId}.", orderId);
            return null;
        }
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
        using var body = new FormUrlEncodedContent(form);
        using var response = await _httpClient.PostAsync(path, body, cancellationToken);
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
            _logger.LogError(ex, "Tabadul returned an unparseable response.");
            return null;
        }
    }

    private static string? ReadQuery(IDictionary<string, string> query, string key)
    {
        // Treat a present-but-blank value as absent so the caller's fallback still applies.
        var value = query.FirstOrDefault(entry => string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase)).Value;
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static void RequireUserId(Guid? userId)
    {
        if (!userId.HasValue || userId.Value == Guid.Empty)
            throw new BadRequestException("A customer ID is required for Tabadul saved cards.");
    }

    private static string? ReadBindingId(TabadulOrderStatusResponse status)
        => !string.IsNullOrWhiteSpace(status.BindingInfo?.BindingId)
            ? status.BindingInfo.BindingId
            : !string.IsNullOrWhiteSpace(status.BindingId) ? status.BindingId : null;

    private static string? ReadLastFour(string? pan)
        => pan is { Length: >= 4 } && pan[^4..].All(char.IsAsciiDigit) ? pan[^4..] : null;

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
