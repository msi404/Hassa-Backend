using Hassa_Backend.Models.Enums;
using Hassa_Backend.Models.Sms;
using Hassa_Backend.Models.Whatsapp;
using Hassa_Backend.Services;
using Hassa_Backend.Services.Auth;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Hassa_Backend.Tests.Security;

public sealed class OtpConcurrencyTests
{
    [Fact]
    public async Task ParallelWrongCodesCannotPreserveAnAttemptForTheCorrectCode()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var sms = new CapturingSmsService();
        var service = new OTPService(
            cache,
            new UnusedWhatsAppService(),
            sms,
            new StubEnvironment { EnvironmentName = Environments.Production },
            NullLogger<OTPService>.Instance);
        const string phone = "9647801234567";

        var generated = await service.GenerateAndSendOtpAsync(phone, OtpDeliveryChannel.SMS);
        Assert.True(generated.IsSuccess);
        Assert.NotNull(sms.Code);

        var wrong = sms.Code == "000000" ? "111111" : "000000";
        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => service.VerifyOtpAsync(phone, wrong)));

        var afterLimit = await service.VerifyOtpAsync(phone, sms.Code!);
        Assert.False(afterLimit.IsSuccess);
    }

    [Fact]
    public async Task TestingEnvironmentIssuesADeterministicCodeWithoutCallingTheProvider()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var sms = new CapturingSmsService();
        var service = new OTPService(
            cache,
            new UnusedWhatsAppService(),
            sms,
            new StubEnvironment { EnvironmentName = "Testing" },
            NullLogger<OTPService>.Instance);
        const string phone = "9647801234568";

        var generated = await service.GenerateAndSendOtpAsync(phone, OtpDeliveryChannel.SMS);

        Assert.True(generated.IsSuccess);
        Assert.Null(sms.Code); // the provider is never called under Testing
        Assert.True((await service.VerifyOtpAsync(phone, "000000")).IsSuccess);
    }

    private sealed class CapturingSmsService : ISmsService
    {
        public string? Code { get; private set; }

        public Task<SmsResponse> SendOtpAsync(
            string phoneNumber,
            string otp,
            string language = "en",
            CancellationToken cancellationToken = default)
        {
            Code = otp;
            return Task.FromResult(new SmsResponse());
        }
    }

    private sealed class UnusedWhatsAppService : IWhatsAppService
    {
        public Task<WhatsAppResponse> SendAuthCodeAsync(
            string phoneNumber,
            string templateName,
            string language,
            string code,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class StubEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
