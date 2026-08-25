using System.Security.Cryptography;
using System.Text;
using Hassa_Backend.Models.LikeCard;
using Hassa_Backend.Services.LikeCard;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Hassa_Backend.Tests.LikeCard;

public sealed class LikeCardServiceTests
{
    private const string SecretKey = "provider-secret-key";
    private const string SecretIV = "provider-secret-iv";

    [Theory]
    [InlineData(CipherEncoding.Base64)]
    [InlineData(CipherEncoding.Base64Url)]
    [InlineData(CipherEncoding.Hex)]
    [InlineData(CipherEncoding.DoubleBase64)]
    public void DecryptSerial_accepts_provider_ciphertext_encodings(CipherEncoding encoding)
    {
        // A short serial produces one 16-byte AES block. Its 32-character hex transport was
        // previously accepted as Base64 and decoded into the 24-byte payload from the incident.
        const string serial = "ABCD-1234";
        var cipherBytes = Encrypt(serial);
        var encoded = encoding switch
        {
            CipherEncoding.Base64 => Convert.ToBase64String(cipherBytes),
            CipherEncoding.Base64Url => Convert.ToBase64String(cipherBytes)
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_'),
            CipherEncoding.Hex => Convert.ToHexString(cipherBytes).ToLowerInvariant(),
            // PHP openssl_encrypt with options=0 returns Base64 text. Some provider integrations
            // Base64 that text again before putting it in JSON.
            CipherEncoding.DoubleBase64 => Convert.ToBase64String(
                Encoding.ASCII.GetBytes(Convert.ToBase64String(cipherBytes))),
            _ => throw new ArgumentOutOfRangeException(nameof(encoding))
        };

        var result = CreateService().DecryptSerial(encoded);

        Assert.Equal(serial, result);
    }

    [Fact]
    public void DecryptSerial_rejects_ciphertext_that_is_not_a_complete_aes_block()
    {
        var encoded = Convert.ToBase64String(new byte[15]);

        var exception = Assert.Throws<CryptographicException>(() =>
            CreateService().DecryptSerial(encoded));

        Assert.Contains("AES block size", exception.Message);
    }

    [Fact]
    public void DecryptSerial_detects_nested_base64_even_when_the_outer_payload_is_aes_aligned()
    {
        // 40 plaintext bytes encrypt to 48 bytes. Their Base64 representation is 64 ASCII bytes,
        // which is itself AES-aligned and must still be recognized as a nested transport layer.
        const string serial = "1234567890123456789012345678901234567890";
        var innerBase64 = Convert.ToBase64String(Encrypt(serial));
        var doubleBase64 = Convert.ToBase64String(Encoding.ASCII.GetBytes(innerBase64));

        var result = CreateService().DecryptSerial(doubleBase64);

        Assert.Equal(serial, result);
    }

    [Fact]
    public async Task Catalog_request_retries_after_a_transient_timeout()
    {
        var handler = new SequencedHandler(attempt => attempt == 1
            ? throw new TaskCanceledException("Simulated timeout")
            : new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent("""{"response":1,"data":[]}""")
            });
        var service = CreateService(handler, options =>
        {
            options.TransientRetryCount = 1;
            options.TransientRetryDelayMilliseconds = 0;
        });

        var products = await service.GetProductsByCategoryAsync(484);

        Assert.Empty(products);
        Assert.Equal(2, handler.Attempts);
    }

    [Fact]
    public async Task Create_order_is_not_retried_after_a_timeout()
    {
        var handler = new SequencedHandler(_ => throw new TaskCanceledException("Simulated timeout"));
        var service = CreateService(handler, options =>
        {
            options.TransientRetryCount = 3;
            options.TransientRetryDelayMilliseconds = 0;
        });

        await Assert.ThrowsAsync<LikeCardApiException>(() =>
            service.CreateBulkOrderAsync(
                "reference",
                [new LikeCardOrderItemRequest(1, 1, "store-product")]));

        Assert.Equal(1, handler.Attempts);
    }

    [Fact]
    public async Task Empty_provider_category_returns_and_caches_an_empty_list()
    {
        var handler = new SequencedHandler(_ => new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent("""{"response":0,"message":"No available products"}""")
        });
        var service = CreateService(handler);

        var first = await service.GetProductsByCategoryAsync(336);
        var second = await service.GetProductsByCategoryAsync(336);

        Assert.Empty(first);
        Assert.Empty(second);
        Assert.Equal(1, handler.Attempts);
    }

    [Theory]
    [InlineData("No available products")]
    [InlineData("no AVAILABLE products.")]
    public async Task Unavailable_requested_product_returns_an_empty_lookup_instead_of_provider_error(string message)
    {
        var handler = new SequencedHandler(_ => new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent($$"""{"response":0,"message":"{{message}}"}""")
        });
        var service = CreateService(handler);

        var products = await service.GetProductsAsync([508]);

        Assert.Empty(products);
        Assert.Equal(1, handler.Attempts);
    }

    [Fact]
    public async Task Requested_product_preserves_unrelated_provider_errors()
    {
        var handler = new SequencedHandler(_ => new HttpResponseMessage(System.Net.HttpStatusCode.OK)
        {
            Content = new StringContent("""{"response":0,"message":"Invalid credentials"}""")
        });
        var service = CreateService(handler);

        var exception = await Assert.ThrowsAsync<LikeCardApiException>(() =>
            service.GetProductsAsync([508]));

        Assert.Equal("Invalid credentials", exception.Message);
    }

    private static LikeCardService CreateService(
        HttpMessageHandler? handler = null,
        Action<LikeCardOptions>? configure = null)
    {
        var options = new LikeCardOptions
        {
            SecretKey = SecretKey,
            SecretIV = SecretIV
        };
        configure?.Invoke(options);

        return new LikeCardService(
            handler is null ? new HttpClient() : new HttpClient(handler),
            Options.Create(options),
            new MemoryCache(new MemoryCacheOptions()),
            NullLogger<LikeCardService>.Instance);
    }

    private static byte[] Encrypt(string plaintext)
    {
        var key = Encoding.ASCII.GetBytes(Sha256Hex(SecretKey))[..32];
        var iv = Encoding.ASCII.GetBytes(Sha256Hex(SecretIV))[..16];

        using var aes = Aes.Create();
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;
        aes.Key = key;
        aes.IV = iv;

        using var encryptor = aes.CreateEncryptor();
        var plainBytes = Encoding.UTF8.GetBytes(plaintext);
        return encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);
    }

    private static string Sha256Hex(string input)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();

    public enum CipherEncoding
    {
        Base64,
        Base64Url,
        Hex,
        DoubleBase64
    }

    private sealed class SequencedHandler(Func<int, HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        public int Attempts { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Attempts++;
            return Task.FromResult(responseFactory(Attempts));
        }
    }
}
