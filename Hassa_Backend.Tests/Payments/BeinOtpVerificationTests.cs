using Hassa_Backend.Controllers;
using Hassa_Backend.Exceptions;
using Hassa_Backend.Models.BeinConnect;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.BeinConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Hassa_Backend.Tests.Payments;

public sealed partial class UserPaymentMethodServiceTests
{
    [Fact]
    public async Task Bein_verify_otp_returns_proof_without_activation_then_put_uses_it()
    {
        await using var fixture = CreateFixture();
        var item = await SeedBeinItem(fixture);
        ConfigureCurrentUser(item.Order.UserId);
        using var otp = new BeinOtpHarness();
        var provider = new SuccessfulBeinConnectClient();
        var keys = new EphemeralDataProtectionProvider();
        var clock = new BeinTestClock();
        var service = CreateBeinService(fixture, provider, otp.Service, new BeinPhoneVerificationService(keys, clock));
        var form = BeinForm("07801234567");
        Assert.True((await service.UpdateSubscriptionAsync(item.Id, form)).RequiresOtp);

        var controller = new BeinController(service);
        var response = Assert.IsType<OkObjectResult>(await controller.VerifySubscriptionOtp(item.Id,
            new BeinOtpVerificationRequest { Phone = "+964 780 123 4567", OtpCode = otp.Code! }, default));
        var proof = Assert.IsType<BaseResponse<BeinOtpVerificationResult>>(response.Value).Data!;
        Assert.True(proof.Verified);
        Assert.NotEmpty(proof.VerificationToken);
        Assert.Equal(clock.GetUtcNow().AddMinutes(5), proof.ExpiresAt);
        Assert.Equal(0, provider.Calls);
        var pending = await fixture.Context.BeinConnectSubscriptions.SingleAsync();
        Assert.False(pending.IsClaimed);
        Assert.Equal("", pending.PhoneNumber);
        Assert.False((await otp.Service.VerifyOtpAsync(form.Phone, otp.Code!)).IsSuccess);

        // A later request uses the same application key ring, without needing the consumed OTP.
        form.VerificationToken = proof.VerificationToken;
        var laterService = CreateBeinService(fixture, provider, otp.Service, new BeinPhoneVerificationService(keys, clock));
        var result = await laterService.UpdateSubscriptionAsync(item.Id, form);
        Assert.True(result.IsClaimed);
        Assert.False(result.RequiresOtp);
        Assert.Equal("9647801234567", result.PhoneNumber);
        Assert.Equal(1, provider.Calls);
        Assert.Equal(1, otp.Sends);
    }

    [Theory]
    [InlineData("wrong")]
    [InlineData("missing")]
    [InlineData("reused")]
    public async Task Bein_verify_otp_rejects_invalid_or_consumed_codes(string state)
    {
        await using var fixture = CreateFixture();
        var item = await SeedBeinItem(fixture);
        ConfigureCurrentUser(item.Order.UserId);
        using var otp = new BeinOtpHarness();
        var provider = new SuccessfulBeinConnectClient();
        var service = CreateBeinService(fixture, provider, otp.Service);
        await service.UpdateSubscriptionAsync(item.Id, BeinForm("07801234567"));
        var request = new BeinOtpVerificationRequest { Phone = "07801234567", OtpCode = otp.Code! };
        if (state == "wrong") request.OtpCode = otp.Code == "000000" ? "111111" : "000000";
        if (state == "missing") request.OtpCode = "";
        if (state == "reused") await service.VerifySubscriptionOtpAsync(item.Id, request);

        var response = Assert.IsType<ObjectResult>(await new BeinController(service)
            .VerifySubscriptionOtp(item.Id, request, default));
        Assert.Equal(400, response.StatusCode);
        Assert.Null(Assert.IsType<BaseResponse<BeinOtpVerificationResult>>(response.Value).Data);
        Assert.Equal(0, provider.Calls);
        Assert.False((await fixture.Context.BeinConnectSubscriptions.SingleAsync()).IsClaimed);
    }

    [Theory]
    [InlineData("user")]
    [InlineData("order-item")]
    [InlineData("phone")]
    [InlineData("expired")]
    [InlineData("tampered")]
    public async Task Bein_put_rejects_proof_outside_its_verified_scope(string mismatch)
    {
        await using var fixture = CreateFixture();
        var item = await SeedBeinItem(fixture);
        ConfigureCurrentUser(item.Order.UserId);
        using var otp = new BeinOtpHarness();
        var provider = new SuccessfulBeinConnectClient();
        var clock = new BeinTestClock();
        var proofs = new BeinPhoneVerificationService(new EphemeralDataProtectionProvider(), clock);
        var proof = proofs.Create(
            mismatch == "user" ? Guid.NewGuid() : item.Order.UserId,
            mismatch == "order-item" ? Guid.NewGuid() : item.Id,
            mismatch == "phone" ? "9647901234567" : "9647801234567");
        if (mismatch == "expired") clock.Advance(TimeSpan.FromMinutes(5));
        var form = BeinForm("07801234567");
        form.VerificationToken = mismatch == "tampered" ? "invalid-proof" : proof.VerificationToken;

        var error = await Assert.ThrowsAsync<BeinOtpException>(() =>
            CreateBeinService(fixture, provider, otp.Service, proofs).UpdateSubscriptionAsync(item.Id, form));
        Assert.Equal(400, error.StatusCode);
        Assert.Equal(0, provider.Calls);
        Assert.Equal(0, otp.Sends);
        Assert.False((await fixture.Context.BeinConnectSubscriptions.SingleAsync()).IsClaimed);
    }

    [Theory]
    [InlineData("not-owner")]
    [InlineData("unpaid")]
    [InlineData("claimed")]
    public async Task Bein_verify_otp_checks_ownership_and_state_before_consuming_code(string state)
    {
        await using var fixture = CreateFixture();
        var item = await SeedBeinItem(fixture);
        ConfigureCurrentUser(state == "not-owner" ? Guid.NewGuid() : item.Order.UserId);
        if (state == "unpaid") item.Order.PaymentStatus = PaymentStatus.Pending;
        if (state == "claimed") item.BeinConnectSubscription!.IsClaimed = true;
        await fixture.Context.SaveChangesAsync();
        using var otp = new BeinOtpHarness();
        await otp.Service.GenerateAndSendOtpAsync("07801234567", OtpDeliveryChannel.SMS);
        var service = CreateBeinService(fixture, new SuccessfulBeinConnectClient(), otp.Service);
        var response = Assert.IsAssignableFrom<ObjectResult>(await new BeinController(service).VerifySubscriptionOtp(item.Id,
            new BeinOtpVerificationRequest { Phone = "07801234567", OtpCode = otp.Code! }, default));

        Assert.Equal(state == "not-owner" ? 404 : 400, response.StatusCode);
        Assert.True((await otp.Service.VerifyOtpAsync("07801234567", otp.Code!)).IsSuccess);
    }

    private sealed class BeinTestClock : TimeProvider
    {
        private DateTimeOffset now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => now;
        public void Advance(TimeSpan duration) => now += duration;
    }
}
