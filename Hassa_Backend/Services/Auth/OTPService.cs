using Hassa_Backend.Models.DTOs.Auth.OTP;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Services;
using Microsoft.Extensions.Caching.Memory;
using System.Security.Cryptography;
using System.Text;

namespace Hassa_Backend.Services.Auth
{
    public interface IOTPServices
    {
        Task<ApiResponse<string>> GenerateAndSendOtpAsync(string phoneNumber, CancellationToken cancellationToken = default);
        Task<ApiResponse<bool>> VerifyOtpAsync(string phoneNumber, string code);
    }

    public class OTPService : IOTPServices
    {
        private const int CodeLength = 6;
        private const int MaxAttempts = 3;
        private const int Pbkdf2Iterations = 100_000;
        private const string WhatsAppTemplateName = "otp_code";
        private const string WhatsAppTemplateLanguage = "ar";
        private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);

        private readonly IMemoryCache _cache;
        private readonly IWhatsAppService _whatsApp;
        private readonly ISmsService _sms;
        private readonly ILogger<OTPService> _logger;

        public OTPService(IMemoryCache cache, IWhatsAppService whatsApp, ISmsService sms, ILogger<OTPService> logger)
        {
            _cache = cache;
            _whatsApp = whatsApp;
            _sms = sms;
            _logger = logger;
        }

        public async Task<ApiResponse<string>> GenerateAndSendOtpAsync(string phoneNumber, CancellationToken cancellationToken = default)
        {
            var code = RandomNumericCode(CodeLength);

            var channel = await TrySendAsync(phoneNumber, code, cancellationToken);
            if (channel is null)
                return ApiResponse<string>.Fail("Failed to send verification code. Please try again later.", 503);

            var salt = RandomNumberGenerator.GetBytes(16);
            var entry = new OtpEntry
            {
                Key = phoneNumber,
                CodeHash = HashCode(code, salt),
                Salt = salt,
                ExpiresAt = DateTimeOffset.UtcNow.Add(Ttl),
                RemainingAttempts = MaxAttempts
            };

            _cache.Set(CacheKey(phoneNumber), entry, Ttl);

            return ApiResponse<string>.Success(phoneNumber, $"Verification code sent via {channel}");
        }

        public Task<ApiResponse<bool>> VerifyOtpAsync(string phoneNumber, string code)
        {
            var key = CacheKey(phoneNumber);

            if (!_cache.TryGetValue(key, out OtpEntry? entry) || entry is null)
                return Task.FromResult(ApiResponse<bool>.Fail("Verification code expired or not found.", 400));

            if (entry.ExpiresAt < DateTimeOffset.UtcNow)
            {
                _cache.Remove(key);
                return Task.FromResult(ApiResponse<bool>.Fail("Verification code has expired.", 400));
            }

            if (entry.RemainingAttempts <= 0)
            {
                _cache.Remove(key);
                return Task.FromResult(ApiResponse<bool>.Fail("Too many failed attempts. Request a new code.", 429));
            }

            var candidateHash = HashCode(code, entry.Salt);
            var isMatch = CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(candidateHash),
                Encoding.UTF8.GetBytes(entry.CodeHash));

            if (!isMatch)
            {
                entry.RemainingAttempts--;
                _cache.Set(key, entry, entry.ExpiresAt - DateTimeOffset.UtcNow);
                return Task.FromResult(ApiResponse<bool>.Fail("Invalid verification code.", 400));
            }

            _cache.Remove(key);
            return Task.FromResult(ApiResponse<bool>.Success(true, "Verification successful"));
        }

        private async Task<string?> TrySendAsync(string phoneNumber, string code, CancellationToken cancellationToken)
        {
            try
            {
                await _whatsApp.SendAuthCodeAsync(phoneNumber, WhatsAppTemplateName, WhatsAppTemplateLanguage, code, cancellationToken);
                return "WhatsApp";
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "WhatsApp OTP delivery failed for {Phone}, falling back to SMS", phoneNumber);
            }

            try
            {
                await _sms.SendOtpAsync(phoneNumber, code, "en", cancellationToken);
                return "SMS";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SMS OTP delivery failed for {Phone}", phoneNumber);
                return null;
            }
        }

        private static string RandomNumericCode(int length)
        {
            var max = (int)Math.Pow(10, length);
            var value = RandomNumberGenerator.GetInt32(0, max);
            return value.ToString(new string('0', length));
        }

        private static string HashCode(string code, byte[] salt) =>
            Convert.ToHexString(Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(code), salt, Pbkdf2Iterations, HashAlgorithmName.SHA256, 32));

        private static string CacheKey(string phoneNumber) => $"otp:{phoneNumber}";
    }
}
