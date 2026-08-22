using System.Net.Http.Json;
using System.Text.Json;
using Hassa_Backend.Exceptions;
using Hassa_Backend.Models.BeinConnect;
using Microsoft.Extensions.Options;

namespace Hassa_Backend.Services.BeinConnect;

public sealed class BeinConnectClient(
    HttpClient httpClient,
    IOptions<BeinConnectOptions> options,
    ILogger<BeinConnectClient> logger) : IBeinConnectClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly BeinConnectOptions _options = options.Value;

    public async Task<IReadOnlyList<BeinProvince>> GetProvincesAsync(
        CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(HttpMethod.Get, "vendor/provinces", null, cancellationToken);
        using var document = await ReadJsonAsync(response, cancellationToken);

        var root = document.RootElement;
        var provinces = root;
        if (root.TryGetProperty("data", out var data))
            provinces = data;
        if (provinces.ValueKind == JsonValueKind.Object &&
            provinces.TryGetProperty("provinces", out var nestedProvinces))
            provinces = nestedProvinces;

        if (provinces.ValueKind != JsonValueKind.Array)
            throw InvalidProviderResponse("provinces");

        try
        {
            return JsonSerializer.Deserialize<List<BeinProvince>>(
                       provinces.GetRawText(), JsonOptions)
                   ?? [];
        }
        catch (JsonException ex)
        {
            throw InvalidProviderResponse("provinces", ex);
        }
    }

    public async Task<JsonElement> CreateSubscriptionAsync(
        string planId,
        string clientName,
        string firstName,
        string lastName,
        string phone,
        int provinceId,
        CancellationToken cancellationToken = default)
    {
        var body = JsonContent.Create(new BeinCreateSubscriptionRequest
        {
            PlanId = planId,
            ClientName = clientName,
            FirstName = firstName,
            LastName = lastName,
            Phone = phone,
            ProvinceId = provinceId
        }, options: JsonOptions);

        using var response = await SendAsync(
            HttpMethod.Post,
            "vendor/subscriptions",
            body,
            cancellationToken);
        using var document = await ReadJsonAsync(response, cancellationToken);

        var subscription = document.RootElement;
        if (subscription.TryGetProperty("data", out var data))
            subscription = data;
        if (subscription.ValueKind == JsonValueKind.Object &&
            subscription.TryGetProperty("subscription", out var nestedSubscription))
            subscription = nestedSubscription;

        if (subscription.ValueKind != JsonValueKind.Object ||
            !subscription.TryGetProperty("id", out _))
            throw InvalidProviderResponse("subscription");

        return subscription.Clone();
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        HttpContent? content,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            throw new InvalidOperationException("BeIN Connect API key is not configured.");

        using var request = new HttpRequestMessage(method, path) { Content = content };
        request.Headers.TryAddWithoutValidation("X-API-Key", _options.ApiKey);
        request.Headers.Accept.ParseAdd("application/json");

        try
        {
            var response = await httpClient.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
                return response;

            var providerMessage = await ReadProviderErrorAsync(response, cancellationToken);
            logger.LogWarning(
                "BeIN Connect rejected {Method} {Path} with HTTP {StatusCode}.",
                method,
                path,
                (int)response.StatusCode);

            response.Dispose();
            throw new BeinConnectApiException(
                providerMessage ?? "BeIN Connect rejected the activation request.",
                (int)response.StatusCode);
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "BeIN Connect request failed on {Path}.", path);
            throw new BeinConnectApiException(
                "BeIN Connect is currently unavailable.",
                innerException: ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "BeIN Connect request timed out on {Path}.", path);
            throw new BeinConnectApiException(
                "BeIN Connect did not respond in time.",
                innerException: ex);
        }
    }

    private static async Task<JsonDocument> ReadJsonAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        }
        catch (JsonException ex)
        {
            throw InvalidProviderResponse("response", ex);
        }
    }

    private static async Task<string?> ReadProviderErrorAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            var raw = await response.Content.ReadAsStringAsync(cancellationToken);
            using var document = JsonDocument.Parse(raw);
            var root = document.RootElement;

            foreach (var key in new[] { "message", "error" })
            {
                if (!root.TryGetProperty(key, out var value))
                    continue;
                if (value.ValueKind == JsonValueKind.String)
                    return value.GetString();
                if (value.ValueKind == JsonValueKind.Object &&
                    value.TryGetProperty("message", out var nested) &&
                    nested.ValueKind == JsonValueKind.String)
                    return nested.GetString();
            }
        }
        catch (JsonException)
        {
        }

        return null;
    }

    private static BeinConnectApiException InvalidProviderResponse(
        string resource,
        Exception? innerException = null)
        => new(
            $"BeIN Connect returned an invalid {resource} response.",
            innerException: innerException);
}
