using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Hassa_Backend.Models.LikeCard;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Hassa_Backend.Services.LikeCard;

public sealed class LikeCardService : ILikeCardService
{
    private const string CategoriesCacheKey = "likecard:categories";
    private const string AllProductsCacheKey = "likecard:all-products";
    private const int MaxConcurrentCategoryRequests = 5;

    private readonly HttpClient _httpClient;
    private readonly LikeCardOptions _options;
    private readonly IMemoryCache _cache;
    private readonly ILogger<LikeCardService> _logger;

    public LikeCardService(HttpClient httpClient, IOptions<LikeCardOptions> options, IMemoryCache cache, ILogger<LikeCardService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _cache = cache;
        _logger = logger;

        if (!string.IsNullOrWhiteSpace(_options.BaseUrl))
            _httpClient.BaseAddress = new Uri(_options.BaseUrl);
    }

    public async Task<LikeCardBalanceResult> GetBalanceAsync(CancellationToken cancellationToken = default)
    {
        var root = await PostAsync("check_balance", additionalParameters: null, cancellationToken);
        return LikeCardBalanceResult.From(root, root.GetRawText());
    }

    public async Task<List<LikeCardCategory>> GetCategoriesAsync(CancellationToken cancellationToken = default)
    {
        if (_cache.TryGetValue(CategoriesCacheKey, out List<LikeCardCategory>? cached) && cached is not null)
            return cached;

        var root = await PostAsync("categories", additionalParameters: null, cancellationToken);
        var categories = root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array
            ? data.EnumerateArray().Select(LikeCardCategory.From).ToList()
            : [];

        _cache.Set(CategoriesCacheKey, categories, TimeSpan.FromMinutes(30));
        return categories;
    }

    public async Task<List<LikeCardProduct>> GetAllProductsAsync(CancellationToken cancellationToken = default)
    {
        if (_cache.TryGetValue(AllProductsCacheKey, out List<LikeCardProduct>? cached) && cached is not null)
            return cached;

        var categories = await GetCategoriesAsync(cancellationToken);
        var leafIds = new List<int>();
        CollectLeafIds(categories, leafIds);

        var results = new ConcurrentBag<LikeCardProduct>();
        using var throttle = new SemaphoreSlim(MaxConcurrentCategoryRequests);

        var tasks = leafIds.Select(async categoryId =>
        {
            await throttle.WaitAsync(cancellationToken);
            try
            {
                var products = await GetProductsByCategoryAsync(categoryId, cancellationToken);
                foreach (var product in products)
                    results.Add(product);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to fetch LikeCard products for leaf category {CategoryId}", categoryId);
            }
            finally
            {
                throttle.Release();
            }
        });

        await Task.WhenAll(tasks);

        var combined = results
            .GroupBy(p => p.ProductId)
            .Select(g => g.First())
            .OrderBy(p => p.ProductId)
            .ToList();

        _cache.Set(AllProductsCacheKey, combined, TimeSpan.FromMinutes(15));
        return combined;
    }

    private static void CollectLeafIds(List<LikeCardCategory> categories, List<int> leafIds)
    {
        foreach (var category in categories)
        {
            if (category.IsLeaf)
                leafIds.Add(category.Id);
            else
                CollectLeafIds(category.Children, leafIds);
        }
    }

    public async Task<List<LikeCardProduct>> GetProductsAsync(IEnumerable<int> productIds, CancellationToken cancellationToken = default)
    {
        var ids = productIds.Distinct().ToList();
        if (ids.Count == 0)
            return [];

        // LikeCard expects a form array. Sending a scalar `ids=508` is silently ignored and
        // returns an unfiltered product list, which makes a valid product appear not found.
        var parameters = ids.Select(id =>
            new KeyValuePair<string, string>("ids[]", id.ToString()));
        var root = await PostAsync("products", parameters, cancellationToken);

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

    private async Task<JsonElement> PostAsync(
        string path,
        IEnumerable<KeyValuePair<string, string>>? additionalParameters,
        CancellationToken cancellationToken)
    {
        var form = new List<KeyValuePair<string, string>>
        {
            new("deviceId", _options.DeviceId),
            new("email", _options.Email),
            new("securityCode", _options.SecurityCode),
            new("langId", _options.LangId.ToString())
        };

        if (additionalParameters is not null)
            form.AddRange(additionalParameters);

        using var content = new FormUrlEncodedContent(form);
        HttpResponseMessage response;
        try
        {
            response = await _httpClient.PostAsync(path, content, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "LikeCard API transport failure on {Path}.", path);
            throw new LikeCardApiException("The LikeCard provider is currently unavailable.", innerException: ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogError(ex, "LikeCard API timed out on {Path}.", path);
            throw new LikeCardApiException("The LikeCard provider did not respond in time.", innerException: ex);
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "LikeCard API rejected {Path} with HTTP {StatusCode}.",
                    path,
                    (int)response.StatusCode);
                throw new LikeCardApiException(
                    $"LikeCard API returned HTTP {(int)response.StatusCode}.",
                    (int)response.StatusCode);
            }

            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(body);
            }
            catch (JsonException ex)
            {
                _logger.LogWarning("LikeCard API returned an invalid response on {Path}.", path);
                throw new LikeCardApiException("LikeCard returned an invalid response.", innerException: ex);
            }

            using (document)
            {
                var root = document.RootElement.Clone();

                if (LikeCardJsonHelpers.TryGetInt(root, "response", out var responseFlag) && responseFlag > 0)
                    return root;

                var message = LikeCardJsonHelpers.GetString(root, "message") ?? "Unknown LikeCard API error.";
                _logger.LogWarning("LikeCard API rejected {Path}: {Message}", path, Truncate(message, 256));
                throw new LikeCardApiException(message);
            }
        }
    }

    private static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];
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
