using Hassa_Backend.Models.Whatsapp;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;

namespace Hassa_Backend.Services
{
    public interface IWhatsAppService
    {
        Task<WhatsAppResponse> SendAuthCodeAsync(
            string phoneNumber,
            string templateName,
            string language,
            string code,
            CancellationToken cancellationToken = default);
    }
    public class WhatsAppService : IWhatsAppService
    {
        private readonly HttpClient _httpClient;
        private readonly WhatsAppOptions _options;
        private readonly ILogger<WhatsAppService> _logger;

        public WhatsAppService(
            HttpClient httpClient,
            IOptions<WhatsAppOptions> options,
            ILogger<WhatsAppService> logger)
        {
            _httpClient = httpClient;
            _options = options.Value;
            _logger = logger;

            _httpClient.BaseAddress = new Uri(_options.BaseUrl);
            _httpClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _options.AccessToken);
        }

        public async Task<WhatsAppResponse> SendAuthCodeAsync(
            string phoneNumber,
            string templateName,
            string language,
            string code,
            CancellationToken cancellationToken = default)
        {
            var request = new SendTemplateRequest
            {
                To = phoneNumber,
                Template = new Template
                {
                    Name = templateName,
                    Language = new Language
                    {
                        Code = language
                    },
                    Components =
                    [
                        new Component
                    {
                        Type = "body",
                        Parameters =
                        [
                            new Parameter
                            {
                                Text = code
                            }
                        ]
                    },
                    new Component
                    {
                        Type = "button",
                        SubType = "url",
                        Index = "0",
                        Parameters =
                        [
                            new Parameter
                            {
                                Text = code
                            }
                        ]
                    }
                    ]
                }
            };

            var response = await _httpClient.PostAsJsonAsync(
                $"{_options.PhoneNumberId}/messages",
                request,
                cancellationToken);

            var content = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("WhatsApp API Error: {Error}", content);

                throw new HttpRequestException(
                    $"WhatsApp API returned {(int)response.StatusCode}: {content}");
            }

            return await response.Content.ReadFromJsonAsync<WhatsAppResponse>(cancellationToken: cancellationToken)
                   ?? throw new InvalidOperationException("Unable to deserialize WhatsApp response.");
        }
    }
}
