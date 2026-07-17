using Hassa_Backend.Models.Nojoom;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Hassa_Backend.Services
{
    public interface INojoomService
    {
        Task<JsonElement> GetCardsAsync(CancellationToken cancellationToken = default);
        Task<JsonElement> GetWalletBalanceAsync(CancellationToken cancellationToken = default);
        Task<JsonElement> GetTransactionsAsync(CancellationToken cancellationToken = default);
        Task<NojoomHoldResult> HoldCardAsync(string companyCardTypeId, CancellationToken cancellationToken = default);
        Task<NojoomPurchaseResult> PurchaseCardAsync(string holdId, CancellationToken cancellationToken = default);
    }

    public class NojoomService : INojoomService
    {
        private readonly HttpClient _httpClient;
        private readonly NojoomOptions _options;
        private readonly ILogger<NojoomService> _logger;

        public NojoomService(
            HttpClient httpClient,
            IOptions<NojoomOptions> options,
            ILogger<NojoomService> logger)
        {
            _httpClient = httpClient;
            _options = options.Value;
            _logger = logger;

            if (!string.IsNullOrWhiteSpace(_options.BaseUrl))
                _httpClient.BaseAddress = new Uri(_options.BaseUrl);

            _httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _options.Token);
        }

        public Task<JsonElement> GetCardsAsync(CancellationToken cancellationToken = default)
            => PostForJsonAsync("companyDashboard/cards", content: null, cancellationToken);

        public Task<JsonElement> GetWalletBalanceAsync(CancellationToken cancellationToken = default)
            => PostForJsonAsync("companyDashboard/walletBalance", content: null, cancellationToken);

        public Task<JsonElement> GetTransactionsAsync(CancellationToken cancellationToken = default)
            => PostForJsonAsync("companyDashboard/transactions", content: null, cancellationToken);

        public async Task<NojoomHoldResult> HoldCardAsync(string companyCardTypeId, CancellationToken cancellationToken = default)
        {
            var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["companyCardTypeId"] = companyCardTypeId
            });

            var raw = await PostForStringAsync("companyDashboard/cardHolder", content, cancellationToken);
            return NojoomHoldResult.From(raw);
        }

        public async Task<NojoomPurchaseResult> PurchaseCardAsync(string holdId, CancellationToken cancellationToken = default)
        {
            var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["hold_id"] = holdId
            });

            var raw = await PostForStringAsync("companyDashboard/purchase", content, cancellationToken);
            return NojoomPurchaseResult.From(raw);
        }

        private async Task<JsonElement> PostForJsonAsync(string path, HttpContent? content, CancellationToken cancellationToken)
        {
            var raw = await PostForStringAsync(path, content, cancellationToken);

            if (string.IsNullOrWhiteSpace(raw))
                return default;

            using var document = JsonDocument.Parse(raw);
            return document.RootElement.Clone();
        }

        private async Task<string> PostForStringAsync(string path, HttpContent? content, CancellationToken cancellationToken)
        {
            var response = await _httpClient.PostAsync(path, content, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Nojoom API Error on {Path}: {StatusCode} {Body}", path, (int)response.StatusCode, body);

                throw new HttpRequestException(
                    $"Nojoom API returned {(int)response.StatusCode} on {path}: {body}");
            }

            return body;
        }
    }
}
