using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Hassa_Backend.Models.LikeCard;
using Microsoft.Extensions.Options;

namespace Hassa_Backend.Services.LikeCard;

public sealed class LikeCardService : ILikeCardService
{
    private readonly HttpClient _httpClient;
    private readonly LikeCardOptions _options;
    private readonly ILogger<LikeCardService> _logger;

    public LikeCardService(HttpClient httpClient, IOptions<LikeCardOptions> options, ILogger<LikeCardService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        if (!string.IsNullOrWhiteSpace(_options.BaseUrl))
            _httpClient.BaseAddress = new Uri(_options.BaseUrl);
    }

    public async Task<LikeCardBalanceResult> GetBalanceAsync(CancellationToken cancellationToken = default)
    {
        var root = await PostAsync("check_balance", additionalParameters: null, cancellationToken);
        return LikeCardBalanceResult.From(root, root.GetRawText());
    }

    public async Task<List<LikeCardProduct>> GetCategoriesAsync(CancellationToken cancellationToken = default)
    {
        var root = await PostAsync("categories", additionalParameters: null, cancellationToken);
        return ReadProductList(root);
    }

    public async Task<List<LikeCardProduct>> GetProductsAsync(IEnumerable<int> productIds, CancellationToken cancellationToken = default)
    {
        var ids = productIds.ToList();
        var root = await PostAsync("products", new Dictionary<string, string>
        {
            ["ids"] = string.Join(",", ids)
        }, cancellationToken);

        return ReadProductList(root);
    }

    public async Task<List<LikeCardProduct>> GetProductsByCategoryAsync(int categoryId, CancellationToken cancellationToken = default)
    {
        var root = await PostAsync("products", new Dictionary<string, string>
        {
            ["categoryId"] = categoryId.ToString()
        }, cancellationToken);

        return ReadProductList(root);
    }

    public async Task<LikeCardBulkOrderResult> CreateBulkOrderAsync(
        string referenceId,
        IEnumerable<LikeCardOrderItemRequest> items,
        CancellationToken cancellationToken = default)
    {
        var time = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var products = items.Select(i => new
        {
            productId = i.ProductId,
            storeProductId = i.StoreProductId,
            quantity = i.Quantity
        });

        var root = await PostAsync("create_order/bulk", new Dictionary<string, string>
        {
            ["time"] = time.ToString(),
            ["hash"] = GenerateHash(time),
            ["referenceId"] = referenceId,
            ["products"] = JsonSerializer.Serialize(products)
        }, cancellationToken);

        return LikeCardBulkOrderResult.From(root, root.GetRawText());
    }

    public async Task<LikeCardBulkOrderDetailsResult> GetBulkOrderAsync(string bulkOrderId, CancellationToken cancellationToken = default)
    {
        var root = await PostAsync("get_bulk_order", new Dictionary<string, string>
        {
            ["bulkOrderId"] = bulkOrderId
        }, cancellationToken);

        return LikeCardBulkOrderDetailsResult.From(root, root.GetRawText());
    }

    public string DecryptSerial(string encryptedSerial)
    {
        var key = Encoding.ASCII.GetBytes(Sha256Hex(_options.SecretKey))[..32];
        var iv = Encoding.ASCII.GetBytes(Sha256Hex(_options.SecretIV))[..16];
        var cipherBytes = Convert.FromBase64String(encryptedSerial);

        using var aes = Aes.Create();
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        aes.Key = key;
        aes.IV = iv;

        using var decryptor = aes.CreateDecryptor();
        var plainBytes = decryptor.TransformFinalBlock(cipherBytes, 0, cipherBytes.Length);
        return Encoding.UTF8.GetString(plainBytes);
    }

    private string GenerateHash(long unixTimeSeconds)
    {
        var email = _options.Email.ToLowerInvariant();
        var payload = $"{unixTimeSeconds}{email}{_options.PhoneNumber}{_options.HashKey}";
        return Sha256Hex(payload);
    }

    private static string Sha256Hex(string input)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();

    private static List<LikeCardProduct> ReadProductList(JsonElement root)
    {
        if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
            return [];

        return data.EnumerateArray().Select(LikeCardProduct.From).ToList();
    }

    private async Task<JsonElement> PostAsync(string path, Dictionary<string, string>? additionalParameters, CancellationToken cancellationToken)
    {
        var form = new Dictionary<string, string>
        {
            ["deviceId"] = _options.DeviceId,
            ["email"] = _options.Email,
            ["securityCode"] = _options.SecurityCode,
            ["langId"] = _options.LangId.ToString()
        };

        if (additionalParameters is not null)
            foreach (var (key, value) in additionalParameters)
                form[key] = value;

        using var content = new FormUrlEncodedContent(form);
        var response = await _httpClient.PostAsync(path, content, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("LikeCard API HTTP error on {Path}: {StatusCode} {Body}", path, (int)response.StatusCode, body);
            throw new LikeCardApiException($"LikeCard API returned {(int)response.StatusCode} on {path}.");
        }

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement.Clone();

        if (LikeCardJsonHelpers.TryGetInt(root, "response", out var responseFlag) && responseFlag > 0)
            return root;

        var message = LikeCardJsonHelpers.GetString(root, "message") ?? "Unknown LikeCard API error.";
        _logger.LogError("LikeCard API Error on {Path}: {Message} {Body}", path, message, body);
        throw new LikeCardApiException(message);
    }
}

internal static class LikeCardJsonHelpers
{
    public static string? GetString(JsonElement obj, string key)
        => obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    public static bool TryGetInt(JsonElement obj, string key, out int value)
    {
        if (obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(key, out var element))
        {
            if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out value))
                return true;
            if (element.ValueKind == JsonValueKind.String && int.TryParse(element.GetString(), out value))
                return true;
        }
        value = 0;
        return false;
    }
}
