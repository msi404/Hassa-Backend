using Hassa_Backend.Exceptions;
using Hassa_Backend.Models.Cards;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Hassa_Backend.Services
{
    public interface ICardsService
    {
        Task<JsonElement> GetCardsAsync(CancellationToken cancellationToken = default);
        Task<JsonElement> GetWalletBalanceAsync(CancellationToken cancellationToken = default);
        Task<JsonElement> GetTransactionsAsync(CancellationToken cancellationToken = default);
        Task<CardHoldResult> HoldCardAsync(string companyCardTypeId, CancellationToken cancellationToken = default);
        Task<CardPurchaseResult> PurchaseCardAsync(string holdId, CancellationToken cancellationToken = default);
    }

    public class CardsService : ICardsService
    {
        private readonly HttpClient _httpClient;
        private readonly CardsOptions _options;
        private readonly ILogger<CardsService> _logger;

        public CardsService(
            HttpClient httpClient,
            IOptions<CardsOptions> options,
            ILogger<CardsService> logger)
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

        public async Task<CardHoldResult> HoldCardAsync(string companyCardTypeId, CancellationToken cancellationToken = default)
        {
            var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["companyCardTypeId"] = companyCardTypeId
            });

            var raw = await PostForStringAsync("companyDashboard/cardHolder", content, cancellationToken);
            return CardHoldResult.From(raw);
        }

        public async Task<CardPurchaseResult> PurchaseCardAsync(string holdId, CancellationToken cancellationToken = default)
        {
            var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["hold_id"] = holdId
            });

            var raw = await PostForStringAsync("companyDashboard/purchase", content, cancellationToken);
            return CardPurchaseResult.From(raw);
        }

        private async Task<JsonElement> PostForJsonAsync(string path, HttpContent? content, CancellationToken cancellationToken)
        {
            var raw = await PostForStringAsync(path, content, cancellationToken);

            if (string.IsNullOrWhiteSpace(raw))
                return default;

            try
            {
                using var document = JsonDocument.Parse(raw);
                return document.RootElement.Clone();
            }
            catch (JsonException ex)
            {
                _logger.LogWarning("Nojoom API returned an invalid response.");
                throw new CardsApiException("The cards provider returned an invalid response.", innerException: ex);
            }
        }

        private async Task<string> PostForStringAsync(string path, HttpContent? content, CancellationToken cancellationToken)
        {
            HttpResponseMessage response;
            try
            {
                response = await _httpClient.PostAsync(path, content, cancellationToken);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "Cards API request failed before receiving a response on {Path}", path);
                throw new CardsApiException("The cards provider is currently unavailable.", innerException: ex);
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Cards API request timed out on {Path}", path);
                throw new CardsApiException("The cards provider did not respond in time.", innerException: ex);
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Nojoom API rejected {Path} with HTTP {StatusCode}.",
                    path,
                    (int)response.StatusCode);

                var message = response.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden
                    ? "The cards provider rejected the configured server credentials."
                    : "The cards provider request failed.";

                throw new CardsApiException(message, (int)response.StatusCode);
            }

            return body;
        }
    }
}
