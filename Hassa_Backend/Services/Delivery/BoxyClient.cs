using System.Net.Http.Json;
using System.Text.Json;
using Hassa_Backend.Models.Boxy;
using Microsoft.Extensions.Options;

namespace Hassa_Backend.Services.Deliveries;

public interface IBoxyClient
{
    Task<BoxyOrderResult> CreateOrderAsync(
        BoxyCreateOrderRequest request,
        CancellationToken cancellationToken = default);

    Task<BoxyOrderSnapshot> GetOrderAsync(
        string orderUid,
        CancellationToken cancellationToken = default);
}

public sealed class BoxyClient(
    HttpClient httpClient,
    IOptions<BoxyOptions> options,
    ILogger<BoxyClient> logger) : IBoxyClient
{
    private readonly BoxyOptions _options = options.Value;
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public async Task<BoxyOrderResult> CreateOrderAsync(
        BoxyCreateOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureConfigured();

        if (request.PaymentType == "COLLECT_ON_DELIVERY" && !string.IsNullOrWhiteSpace(request.CustomId))
        {
            var existing = await FindOrderByCustomIdAsync(request.CustomId, cancellationToken);
            if (existing is not null)
                return existing;
        }

        using var message = new HttpRequestMessage(HttpMethod.Post, "merchants/orders/request")
        {
            Content = JsonContent.Create(request)
        };
        message.Headers.Add("api-key", _options.ApiKey);
        message.Headers.Add("api-secret", _options.ApiSecret);

        using var response = await httpClient.SendAsync(message, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        BoxyApiResponse? result = null;
        if (!string.IsNullOrWhiteSpace(content))
        {
            try
            {
                result = JsonSerializer.Deserialize<BoxyApiResponse>(content, SerializerOptions);
            }
            catch (JsonException ex)
            {
                logger.LogWarning(ex, "Boxy returned a non-JSON response with HTTP {StatusCode}", (int)response.StatusCode);
            }
        }

        BoxyOrderResult? boxyOrder = null;
        if (response.IsSuccessStatusCode &&
            string.Equals(result?.Status, "success", StringComparison.OrdinalIgnoreCase) &&
            result?.Object is JsonElement responseObject &&
            responseObject.ValueKind == JsonValueKind.Object)
        {
            try
            {
                boxyOrder = responseObject.Deserialize<BoxyCreateOrderResult>(SerializerOptions)?.Order;
            }
            catch (JsonException ex)
            {
                logger.LogWarning(ex, "Boxy returned an unexpected success payload with HTTP {StatusCode}", (int)response.StatusCode);
            }
        }

        if (!response.IsSuccessStatusCode ||
            !string.Equals(result?.Status, "success", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(boxyOrder?.Uid))
        {
            var providerMessage = ExtractProviderMessage(content, result?.Message)
                ?? "Boxy did not accept the delivery order.";
            if (providerMessage.Contains("Unauthenticated", StringComparison.OrdinalIgnoreCase))
            {
                providerMessage =
                    $"Boxy authentication failed for '{httpClient.BaseAddress?.Host}'. " +
                    "Verify that Boxy__ApiKey and Boxy__ApiSecret are active credentials for the configured Boxy environment.";
            }
            logger.LogError(
                "Boxy create-order failed with HTTP {StatusCode}, provider code {ProviderCode}: {ProviderMessage}",
                (int)response.StatusCode,
                ReadProviderCode(result?.Code),
                providerMessage);
            throw new BoxyApiException(
                providerMessage,
                (int)response.StatusCode,
                ReadProviderCode(result?.Code));
        }

        return boxyOrder;
    }

    public async Task<BoxyOrderSnapshot> GetOrderAsync(
        string orderUid,
        CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        if (string.IsNullOrWhiteSpace(orderUid))
            throw new ArgumentException("A Boxy order UID is required.", nameof(orderUid));

        using var message = new HttpRequestMessage(
            HttpMethod.Get,
            $"merchants/orders/{Uri.EscapeDataString(orderUid)}");
        message.Headers.Add("api-key", _options.ApiKey);
        message.Headers.Add("api-secret", _options.ApiSecret);

        using var response = await httpClient.SendAsync(message, cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        BoxyApiResponse? result = null;

        if (!string.IsNullOrWhiteSpace(content))
        {
            try
            {
                result = JsonSerializer.Deserialize<BoxyApiResponse>(content, SerializerOptions);
            }
            catch (JsonException ex)
            {
                logger.LogWarning(
                    ex,
                    "Boxy returned an invalid order-status response with HTTP {StatusCode}",
                    (int)response.StatusCode);
            }
        }

        BoxyOrderSnapshot? snapshot = null;
        if (response.IsSuccessStatusCode &&
            string.Equals(result?.Status, "success", StringComparison.OrdinalIgnoreCase) &&
            result?.Object is JsonElement responseObject &&
            responseObject.ValueKind == JsonValueKind.Object)
        {
            try
            {
                snapshot = responseObject.Deserialize<BoxyOrderSnapshot>(SerializerOptions);
            }
            catch (JsonException ex)
            {
                logger.LogWarning(ex, "Boxy returned an unexpected order-status payload.");
            }
        }

        if (!response.IsSuccessStatusCode ||
            !string.Equals(result?.Status, "success", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(snapshot?.Uid))
        {
            var providerMessage = ExtractProviderMessage(content, result?.Message)
                ?? "Boxy did not return the delivery order.";
            logger.LogWarning(
                "Boxy get-order failed for {OrderUid} with HTTP {StatusCode}, provider code {ProviderCode}: {ProviderMessage}",
                orderUid,
                (int)response.StatusCode,
                ReadProviderCode(result?.Code),
                providerMessage);
            throw new BoxyApiException(
                providerMessage,
                (int)response.StatusCode,
                ReadProviderCode(result?.Code));
        }

        return snapshot;
    }

    private async Task<BoxyOrderResult?> FindOrderByCustomIdAsync(string customId, CancellationToken cancellationToken)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get,
            $"merchants/orders/custom-id/{Uri.EscapeDataString(customId)}");
        message.Headers.Add("api-key", _options.ApiKey);
        message.Headers.Add("api-secret", _options.ApiSecret);
        using var response = await httpClient.SendAsync(message, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            return null;
        // Never create another shipment when the lookup itself failed or was inconclusive.
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        BoxyApiResponse? result;
        try { result = JsonSerializer.Deserialize<BoxyApiResponse>(body, SerializerOptions); }
        catch (JsonException) { throw new BoxyApiException("Boxy returned an invalid shipment lookup response.", 502); }
        if (!response.IsSuccessStatusCode ||
            !string.Equals(result?.Status, "success", StringComparison.OrdinalIgnoreCase))
            throw new BoxyApiException("Unable to check for an existing Boxy shipment. Retry confirmation later.", (int)response.StatusCode);
        var existing = result?.Object?.Deserialize<BoxyOrderResult>(SerializerOptions);
        if (string.IsNullOrWhiteSpace(existing?.Uid))
            throw new BoxyApiException("Boxy shipment lookup did not return an order UID.", 502);
        return existing;
    }

    private void EnsureConfigured()
    {
        if (httpClient.BaseAddress is null)
            throw new BoxyApiException("Boxy:BaseUrl is not configured.", 503);
        if (IsPlaceholder(_options.ApiKey) || IsPlaceholder(_options.ApiSecret))
            throw new BoxyApiException(
                "Boxy API credentials are not configured. Replace the appsettings placeholders or set Boxy__ApiKey and Boxy__ApiSecret.",
                503);
    }

    private static bool IsPlaceholder(string? value)
        => string.IsNullOrWhiteSpace(value) ||
           string.Equals(value, "your-api-key", StringComparison.OrdinalIgnoreCase) ||
           string.Equals(value, "your-api-secret", StringComparison.OrdinalIgnoreCase);

    private static string? ReadProviderCode(JsonElement? code)
    {
        if (code is not { } value || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return null;

        return value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
    }

    private static string? ExtractProviderMessage(string content, string? parsedMessage)
    {
        var primaryMessage = string.IsNullOrWhiteSpace(parsedMessage) ? null : parsedMessage;
        if (string.IsNullOrWhiteSpace(content))
            return primaryMessage;

        try
        {
            using var document = JsonDocument.Parse(content);
            var root = document.RootElement;

            if (primaryMessage is null)
            {
                foreach (var propertyName in new[] { "message", "detail", "title", "error_description" })
                {
                    if (TryGetProperty(root, propertyName, out var property) &&
                        property.ValueKind == JsonValueKind.String &&
                        !string.IsNullOrWhiteSpace(property.GetString()))
                    {
                        primaryMessage = property.GetString();
                        break;
                    }
                }
            }

            if (primaryMessage is null && TryGetProperty(root, "error", out var error))
            {
                if (error.ValueKind == JsonValueKind.String)
                    primaryMessage = error.GetString();
                else if (error.ValueKind == JsonValueKind.Object &&
                         TryGetProperty(error, "message", out var errorMessage) &&
                         errorMessage.ValueKind == JsonValueKind.String)
                    primaryMessage = errorMessage.GetString();
            }

            var validationMessages = new List<string>();
            if (TryGetProperty(root, "errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in errors.EnumerateObject())
                {
                    if (property.Value.ValueKind == JsonValueKind.String)
                    {
                        validationMessages.Add($"{property.Name}: {property.Value.GetString()}");
                    }
                    else if (property.Value.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in property.Value.EnumerateArray())
                        {
                            if (item.ValueKind == JsonValueKind.String)
                                validationMessages.Add($"{property.Name}: {item.GetString()}");
                            if (validationMessages.Count == 5)
                                break;
                        }
                    }

                    if (validationMessages.Count == 5)
                        break;
                }
            }

            if (validationMessages.Count > 0)
            {
                var details = string.Join("; ", validationMessages);
                return primaryMessage is null ? details : $"{primaryMessage} {details}";
            }
        }
        catch (JsonException)
        {
            // The caller uses a safe generic message for non-JSON provider responses.
        }

        return primaryMessage;
    }

    private static bool TryGetProperty(JsonElement element, string propertyName, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }
}

public sealed class BoxyApiException(
    string message,
    int statusCode,
    string? providerCode = null) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string? ProviderCode { get; } = providerCode;
}
