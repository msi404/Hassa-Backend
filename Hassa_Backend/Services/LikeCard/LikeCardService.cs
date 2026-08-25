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
        var failedCategoryIds = new ConcurrentBag<int>();
        var maxConcurrency = Math.Clamp(_options.MaxConcurrentCatalogRequests, 1, 5);
        using var throttle = new SemaphoreSlim(maxConcurrency);

        var tasks = leafIds.Select(async categoryId =>
        {
            await throttle.WaitAsync(cancellationToken);
            try
            {
                var products = await GetProductsByCategoryAsync(categoryId, cancellationToken);
                foreach (var product in products)
                    results.Add(product);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                failedCategoryIds.Add(categoryId);
                _logger.LogWarning(ex, "Failed to fetch LikeCard products for leaf category {CategoryId}", categoryId);
            }
            finally
            {
                throttle.Release();
            }
        });

        await Task.WhenAll(tasks);

        if (!failedCategoryIds.IsEmpty)
        {
            throw new LikeCardApiException(
                $"The LikeCard catalog could not be loaded completely ({failedCategoryIds.Count} categories failed).");
        }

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

        JsonElement root;
        try
        {
            root = await PostAsync("products", parameters, cancellationToken);
        }
        catch (LikeCardApiException ex) when (IsNoAvailableProductsError(ex))
        {
            // LikeCard reports a requested product that is no longer sellable as an API-level
            // error instead of returning an unavailable product row. Treat that response as an
            // empty lookup so callers can update the local catalog state rather than emit a 502.
            _logger.LogInformation(
                "LikeCard reported no available products for requested product ids {ProductIds}.",
                string.Join(",", ids));
            return [];
        }

        return ReadProductList(root);
    }

    public async Task<List<LikeCardProduct>> GetProductsByCategoryAsync(int categoryId, CancellationToken cancellationToken = default)
    {
        var cacheKey = $"likecard:category:{categoryId}";
        if (_cache.TryGetValue(cacheKey, out List<LikeCardProduct>? cached) && cached is not null)
            return cached;

        JsonElement root;
        try
        {
            root = await PostAsync("products", new Dictionary<string, string>
            {
                ["categoryId"] = categoryId.ToString()
            }, cancellationToken);
        }
        catch (LikeCardApiException ex) when (IsNoAvailableProductsError(ex))
        {
            _logger.LogDebug("LikeCard leaf category {CategoryId} contains no products.", categoryId);
            var empty = new List<LikeCardProduct>();
            _cache.Set(cacheKey, empty, TimeSpan.FromMinutes(15));
            return empty;
        }

        var products = ReadProductList(root);
        _cache.Set(cacheKey, products, TimeSpan.FromMinutes(15));
        return products;
    }

    private static bool IsNoAvailableProductsError(LikeCardApiException exception)
        => string.Equals(
            exception.Message.Trim().TrimEnd('.'),
            "No available products",
            StringComparison.OrdinalIgnoreCase);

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
        var cipherBytes = DecodeCipherBytes(encryptedSerial);

        using var aes = Aes.Create();
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        aes.Key = key;
        aes.IV = iv;

        using var decryptor = aes.CreateDecryptor();
        var plainBytes = decryptor.TransformFinalBlock(cipherBytes, 0, cipherBytes.Length);
        return Encoding.UTF8.GetString(plainBytes);
    }

    private static byte[] DecodeCipherBytes(string encryptedSerial)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(encryptedSerial);
        var encoded = encryptedSerial.Trim();

        // LikeCard responses have used both hex and Base64 transports. A hex AES block is also
        // valid Base64 text, so it must be identified before attempting Base64 decoding.
        byte[] cipherBytes;
        if (encoded.Length % 32 == 0 && encoded.All(Uri.IsHexDigit))
        {
            cipherBytes = Convert.FromHexString(encoded);
        }
        else
        {
            // Accept standard Base64 as well as unpadded Base64URL responses.
            var normalized = encoded.Replace('-', '+').Replace('_', '/');
            var remainder = normalized.Length % 4;
            if (remainder == 1)
                throw new CryptographicException("LikeCard serial ciphertext has an invalid encoding length.");

            if (remainder > 0)
                normalized = normalized.PadRight(normalized.Length + 4 - remainder, '=');

            try
            {
                cipherBytes = Convert.FromBase64String(normalized);
            }
            catch (FormatException ex)
            {
                throw new CryptographicException("LikeCard serial ciphertext is not valid Base64 or hex.", ex);
            }
        }

        // PHP integrations commonly call openssl_encrypt without OPENSSL_RAW_DATA (which already
        // returns Base64) and then Base64-encode that result once more for transport. Detect that
        // nested representation before checking AES alignment.
        if (TryDecodeNestedBase64(cipherBytes, out var nestedCipherBytes))
            cipherBytes = nestedCipherBytes;

        if (cipherBytes.Length == 0 || cipherBytes.Length % 16 != 0)
            throw new CryptographicException("LikeCard serial ciphertext is not aligned to the AES block size.");

        return cipherBytes;
    }

    private static bool TryDecodeNestedBase64(byte[] bytes, out byte[] cipherBytes)
    {
        cipherBytes = [];
        if (bytes.Length == 0 || bytes.Any(value => value > 0x7F))
            return false;

        var encoded = Encoding.ASCII.GetString(bytes);
        if (encoded.Any(character =>
                !char.IsAsciiLetterOrDigit(character)
                && character is not '+' and not '/' and not '-' and not '_' and not '='))
            return false;

        var normalized = encoded.Replace('-', '+').Replace('_', '/');
        var remainder = normalized.Length % 4;
        if (remainder == 1)
            return false;
        if (remainder > 0)
            normalized = normalized.PadRight(normalized.Length + 4 - remainder, '=');

        try
        {
            var decoded = Convert.FromBase64String(normalized);
            if (decoded.Length == 0 || decoded.Length % 16 != 0)
                return false;

            cipherBytes = decoded;
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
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

        var response = await SendAsync(path, form, cancellationToken);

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

    private async Task<HttpResponseMessage> SendAsync(
        string path,
        List<KeyValuePair<string, string>> form,
        CancellationToken cancellationToken)
    {
        var attempts = IsSafeToRetry(path)
            ? Math.Clamp(_options.TransientRetryCount, 0, 3) + 1
            : 1;

        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            Exception? transientFailure = null;
            try
            {
                using var content = new FormUrlEncodedContent(form);
                return await _httpClient.PostAsync(path, content, cancellationToken);
            }
            catch (HttpRequestException ex)
            {
                transientFailure = ex;
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                transientFailure = ex;
            }

            if (attempt < attempts)
            {
                _logger.LogWarning(
                    transientFailure,
                    "LikeCard {Path} request failed transiently (attempt {Attempt}/{Attempts}); retrying.",
                    path,
                    attempt,
                    attempts);

                var delay = TimeSpan.FromMilliseconds(
                    Math.Clamp(_options.TransientRetryDelayMilliseconds, 0, 10_000) * attempt);
                if (delay > TimeSpan.Zero)
                    await Task.Delay(delay, cancellationToken);
                continue;
            }

            if (transientFailure is TaskCanceledException)
            {
                _logger.LogError(transientFailure, "LikeCard API timed out on {Path} after {Attempts} attempt(s).", path, attempts);
                throw new LikeCardApiException("The LikeCard provider did not respond in time.", innerException: transientFailure);
            }

            _logger.LogError(transientFailure, "LikeCard API transport failure on {Path} after {Attempts} attempt(s).", path, attempts);
            throw new LikeCardApiException("The LikeCard provider is currently unavailable.", innerException: transientFailure);
        }

        throw new InvalidOperationException("The LikeCard request loop ended unexpectedly.");
    }

    private static bool IsSafeToRetry(string path)
        => path is "check_balance" or "categories" or "products" or "get_bulk_order";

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
