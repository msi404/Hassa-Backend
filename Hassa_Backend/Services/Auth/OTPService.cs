using Hassa_Backend.Models.DTOs.Auth.OTP;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.Enums;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Hosting;
using System.Security.Cryptography;
using System.Text;

namespace Hassa_Backend.Services.Auth
{
    public interface IOTPServices
    {
        Task<BaseResponse<string>> GenerateAndSendOtpAsync(
            string phoneNumber,
            OtpDeliveryChannel channel,
            CancellationToken cancellationToken = default);
        Task<BaseResponse<bool>> VerifyOtpAsync(string phoneNumber, string code);
        Task<BaseResponse<bool>> VerifyOtpNoDeleteAsync(string phoneNumber, string code);
    }

    public class OTPService : IOTPServices
    {
        private const int CodeLength = 6;
        private const int MaxAttempts = 3;
        private const int Pbkdf2Iterations = 100_000;
        private const string WhatsAppTemplateName = "auth";
        private const string WhatsAppTemplateLanguage = "ar";

        // The e2e suite runs against real Postgres but has no live SMS/WhatsApp credentials, so
        // logins that now require an OTP need a deterministic, network-free code to complete with.
        private const string TestingOtpCode = "000000";
        private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);

        private readonly IMemoryCache _cache;
        private readonly IWhatsAppService _whatsApp;
        private readonly ISmsService _sms;
        private readonly IHostEnvironment _environment;
        private readonly ILogger<OTPService> _logger;

        public OTPService(
            IMemoryCache cache,
            IWhatsAppService whatsApp,
            ISmsService sms,
            IHostEnvironment environment,
            ILogger<OTPService> logger)
        {
            _cache = cache;
            _whatsApp = whatsApp;
            _sms = sms;
            _environment = environment;
            _logger = logger;
        }

        public async Task<BaseResponse<string>> GenerateAndSendOtpAsync(
            string phoneNumber,
            OtpDeliveryChannel channel,
            CancellationToken cancellationToken = default)
        {
            if (!Enum.IsDefined(channel))
                return BaseResponse<string>.Fail("OTP channel must be SMS or WHATSAPP.", 400);

            var normalizedPhoneNumber = NormalizeIraqiPhoneNumber(phoneNumber);
            if (normalizedPhoneNumber is null)
                return BaseResponse<string>.Fail("Invalid Iraqi phone number format.", 400);

            var isTesting = _environment.IsEnvironment("Testing");
            var code = isTesting ? TestingOtpCode : RandomNumericCode(CodeLength);

            if (!isTesting)
            {
                var wasSent = await TrySendAsync(normalizedPhoneNumber, code, channel, cancellationToken);
                if (!wasSent)
                    return BaseResponse<string>.Fail("Failed to send verification code. Please try again later.", 503);
            }

            var salt = RandomNumberGenerator.GetBytes(16);
            var entry = new OtpEntry
            {
                Key = normalizedPhoneNumber,
                CodeHash = HashCode(code, salt),
                Salt = salt,
                ExpiresAt = DateTimeOffset.UtcNow.Add(Ttl),
                RemainingAttempts = MaxAttempts
            };

            _cache.Set(CacheKey(normalizedPhoneNumber), entry, Ttl);

            return BaseResponse<string>.Success(phoneNumber, $"Verification code sent via {channel}");
        }

        public Task<BaseResponse<bool>> VerifyOtpNoDeleteAsync(string phoneNumber, string code)
        {
            var normalizedPhoneNumber = NormalizeIraqiPhoneNumber(phoneNumber);
            if (normalizedPhoneNumber is null)
                return Task.FromResult(BaseResponse<bool>.Fail("Invalid Iraqi phone number format.", 400));

            var key = CacheKey(normalizedPhoneNumber);

            if (!_cache.TryGetValue(key, out OtpEntry? entry) || entry is null)
                return Task.FromResult(BaseResponse<bool>.Fail("Verification code expired or not found.", 400));

            lock (entry.SyncRoot)
            {
                if (entry.ExpiresAt < DateTimeOffset.UtcNow)
                {
                    _cache.Remove(key);
                    return Task.FromResult(BaseResponse<bool>.Fail("Verification code has expired.", 400));
                }

                if (entry.RemainingAttempts <= 0)
                {
                    _cache.Remove(key);
                    return Task.FromResult(BaseResponse<bool>.Fail("Too many failed attempts. Request a new code.", 429));
                }

                var candidateHash = HashCode(code, entry.Salt);
                var isMatch = CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(candidateHash),
                    Encoding.UTF8.GetBytes(entry.CodeHash));

                if (!isMatch)
                {
                    entry.RemainingAttempts--;
                    if (entry.RemainingAttempts == 0)
                        _cache.Remove(key);
                    else
                        _cache.Set(key, entry, entry.ExpiresAt - DateTimeOffset.UtcNow);
                    return Task.FromResult(BaseResponse<bool>.Fail("Invalid verification code.", 400));
                }

                return Task.FromResult(BaseResponse<bool>.Success(true, "Verification successful"));
            }
        }
        public Task<BaseResponse<bool>> VerifyOtpAsync(string phoneNumber, string code)
        {
            var normalizedPhoneNumber = NormalizeIraqiPhoneNumber(phoneNumber);
            if (normalizedPhoneNumber is null)
                return Task.FromResult(BaseResponse<bool>.Fail("Invalid Iraqi phone number format.", 400));

            var key = CacheKey(normalizedPhoneNumber);

            if (!_cache.TryGetValue(key, out OtpEntry? entry) || entry is null)
                return Task.FromResult(BaseResponse<bool>.Fail("Verification code expired or not found.", 400));

            lock (entry.SyncRoot)
            {
                if (entry.ExpiresAt < DateTimeOffset.UtcNow)
                {
                    _cache.Remove(key);
                    return Task.FromResult(BaseResponse<bool>.Fail("Verification code has expired.", 400));
                }

                if (entry.RemainingAttempts <= 0)
                {
                    _cache.Remove(key);
                    return Task.FromResult(BaseResponse<bool>.Fail("Too many failed attempts. Request a new code.", 429));
                }

                var candidateHash = HashCode(code, entry.Salt);
                var isMatch = CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(candidateHash),
                    Encoding.UTF8.GetBytes(entry.CodeHash));

                if (!isMatch)
                {
                    entry.RemainingAttempts--;
                    if (entry.RemainingAttempts == 0)
                        _cache.Remove(key);
                    else
                        _cache.Set(key, entry, entry.ExpiresAt - DateTimeOffset.UtcNow);
                    return Task.FromResult(BaseResponse<bool>.Fail("Invalid verification code.", 400));
                }

                _cache.Remove(key);
                return Task.FromResult(BaseResponse<bool>.Success(true, "Verification successful"));
            }
        }

        private async Task<bool> TrySendAsync(
            string phoneNumber,
            string code,
            OtpDeliveryChannel channel,
            CancellationToken cancellationToken)
        {
            try
            {
                switch (channel)
                {
                    case OtpDeliveryChannel.SMS:
                        await _sms.SendOtpAsync(phoneNumber, code, "en", cancellationToken);
                        break;
                    case OtpDeliveryChannel.WHATSAPP:
                        await _whatsApp.SendAuthCodeAsync(
                            phoneNumber,
                            WhatsAppTemplateName,
                            WhatsAppTemplateLanguage,
                            code,
                            cancellationToken);
                        break;
                    default:
                        return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "{Channel} OTP delivery failed for {Phone}", channel, phoneNumber);
                return false;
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

        private static string? NormalizeIraqiPhoneNumber(string phoneNumber)
        {
            if (string.IsNullOrWhiteSpace(phoneNumber))
                return null;

            var value = phoneNumber.Trim()
                .Replace(" ", string.Empty)
                .Replace("-", string.Empty)
                .Replace("(", string.Empty)
                .Replace(")", string.Empty);

            if (value.StartsWith('+'))
                value = value[1..];

            if (value.StartsWith("00964", StringComparison.Ordinal))
                value = value[2..];
            else if (value.Length == 11 && value.StartsWith('0'))
                value = "964" + value[1..];
            else if (value.Length == 10 && value.StartsWith('7'))
                value = "964" + value;

            return value.Length == 13 &&
                   value.StartsWith("9647", StringComparison.Ordinal) &&
                   value.All(character => character is >= '0' and <= '9')
                ? value
                : null;
        }

        private static string CacheKey(string phoneNumber) => $"otp:{phoneNumber}";
    }
}
