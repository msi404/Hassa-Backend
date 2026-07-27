using Hassa_Backend.Models.Sms;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Hassa_Backend.Services
{
    public interface ISmsService
    {
        Task<SmsResponse> SendOtpAsync(
            string phoneNumber,
            string otp,
            string language = "en",
            CancellationToken cancellationToken = default);
    }
    public class SmsService : ISmsService
    {
        private readonly HttpClient _httpClient;
        private readonly SmsOptions _options;
        private readonly ILogger<SmsService> _logger;

        public SmsService(
            HttpClient httpClient,
            IOptions<SmsOptions> options,
            ILogger<SmsService> logger)
        {
            _httpClient = httpClient;
            _options = options.Value;
            _logger = logger;

            _httpClient.BaseAddress = new Uri(_options.BaseUrl);

            // Remove this if StandingTech doesn't require authentication.
            _httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _options.ApiKey);
        }

        public async Task<SmsResponse> SendOtpAsync(
            string phoneNumber,
            string otp,
            string language = "en",
            CancellationToken cancellationToken = default)
        {
            var request = new SendOtpRequest
            {
                Recipient = phoneNumber,
                SenderId = _options.SenderId,
                Message = otp,
                Language = language

            };
            var json = JsonSerializer.Serialize(request);
            using var requestMessage = new HttpRequestMessage(HttpMethod.Post, "api/v5/otp/send")
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };


            using var response = await _httpClient.SendAsync(requestMessage, cancellationToken);

            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("StandingTech SMS Error: {Error}", content);

                throw new HttpRequestException(
                    $"StandingTech returned {(int)response.StatusCode}: {content}");
            }

            return await response.Content.ReadFromJsonAsync<SmsResponse>(cancellationToken: cancellationToken)
                   ?? throw new InvalidOperationException("Unable to deserialize SMS response.");
        }
    }
}
