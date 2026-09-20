using Hassa_Backend.Data;
using Hassa_Backend.Models.DTOs.Auth;
using Hassa_Backend.Models.DTOs.Auth.OTP;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Hassa_Backend.Tests.Security;

// Dashboard/staff login (AuthController) must never issue tokens from a password alone - every
// login has to clear an OTP challenge too. This does not apply to CustomerAuthController, which
// was already phone+OTP only and is untouched.
public sealed class AuthServiceOtpTests
{
    private const string Password = "Correct#Horse9";

    // AuthService.Login sends the OTP to "964" + form.phoneNumber (the login request's own,
    // optional phone field), not to the resolved user's PhoneNumber - so these tests supply it
    // explicitly alongside Username. Logging in with Username alone currently sends the OTP to an
    // invalid "964" target and always fails; see the chat summary for this pre-existing bug.
    [Fact]
    public async Task Login_sends_an_otp_and_withholds_tokens_even_with_the_correct_password()
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.CreateUserAsync("otp.user1", "7701111111");

        var response = await fixture.AuthService.Login(new LoginReqDTO
        {
            Username = "otp.user1",
            phoneNumber = "7701111111",
            Password = Password
        });

        Assert.False(response.IsSuccess);
        Assert.Equal(222, response.StateCode);
        Assert.Equal("7701111111", response.Message);
        Assert.Null(response.Data);
        Assert.Equal(1, fixture.Otp.SendCount);
        Assert.Equal("9647701111111", fixture.Otp.LastPhoneNumber);
    }

    [Fact]
    public async Task Login_rejects_a_wrong_password_without_sending_an_otp()
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.CreateUserAsync("otp.user2", "7701111112");

        var response = await fixture.AuthService.Login(new LoginReqDTO
        {
            Username = "otp.user2",
            phoneNumber = "7701111112",
            Password = "wrong-password"
        });

        Assert.False(response.IsSuccess);
        Assert.Equal(401, response.StateCode);
        Assert.Equal(0, fixture.Otp.SendCount);
    }

    [Fact]
    public async Task VerifyOtp_issues_tokens_after_login_triggers_the_code()
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.CreateUserAsync("otp.user3", "7701111113");
        await fixture.AuthService.Login(new LoginReqDTO
        {
            Username = "otp.user3",
            phoneNumber = "7701111113",
            Password = Password
        });

        var response = await fixture.AuthService.VerifyOTP(new OTPVerificationDTO
        {
            PhoneNumber = "7701111113",
            OTPCode = "999999"
        });

        Assert.True(response.IsSuccess);
        Assert.NotNull(response.Data);
        Assert.Equal("otp.user3", response.Data!.Username);
        Assert.Equal("test-token", response.Data.Token);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        public required AuthService AuthService { get; init; }
        public required FakeOtpService Otp { get; init; }
        public required UserManager<User> UserManager { get; init; }
        public required ServiceProvider Provider { get; init; }

        public static async Task<Fixture> CreateAsync()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddDbContext<AppData>(options => options.UseInMemoryDatabase(Guid.NewGuid().ToString()));
            services.AddIdentityCore<User>(options =>
                {
                    options.Password.RequireDigit = true;
                    options.Password.RequireLowercase = true;
                    options.Password.RequireUppercase = true;
                    options.Password.RequireNonAlphanumeric = true;
                    options.Password.RequiredLength = 10;
                    options.Password.RequiredUniqueChars = 4;
                })
                .AddRoles<ApplicationRole>()
                .AddEntityFrameworkStores<AppData>();

            var provider = services.BuildServiceProvider();
            var context = provider.GetRequiredService<AppData>();
            await context.Database.EnsureCreatedAsync();

            var userManager = provider.GetRequiredService<UserManager<User>>();
            var roleManager = provider.GetRequiredService<RoleManager<ApplicationRole>>();
            var otp = new FakeOtpService();
            var tokenService = new FakeTokenService();
            var authService = new AuthService(context, userManager, roleManager, otp, tokenService);

            return new Fixture
            {
                AuthService = authService,
                Otp = otp,
                UserManager = userManager,
                Provider = provider
            };
        }

        public async Task CreateUserAsync(string username, string phoneNumber)
        {
            var user = new User { UserName = username, PhoneNumber = phoneNumber, Email = $"{username}@example.test" };
            var result = await UserManager.CreateAsync(user, Password);
            Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Description)));
        }

        public ValueTask DisposeAsync()
        {
            Provider.Dispose();
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FakeOtpService : IOTPServices
    {
        public int SendCount { get; private set; }
        public string? LastPhoneNumber { get; private set; }

        public Task<BaseResponse<string>> GenerateAndSendOtpAsync(
            string phoneNumber, OtpDeliveryChannel channel, CancellationToken cancellationToken = default)
        {
            SendCount++;
            LastPhoneNumber = phoneNumber;
            return Task.FromResult(BaseResponse<string>.Success(phoneNumber, "sent"));
        }

        public Task<BaseResponse<bool>> VerifyOtpAsync(string phoneNumber, string code) =>
            Task.FromResult(BaseResponse<bool>.Success(true));

        public Task<BaseResponse<bool>> VerifyOtpNoDeleteAsync(string phoneNumber, string code) =>
            VerifyOtpAsync(phoneNumber, code);
    }

    private sealed class FakeTokenService : ITokenService
    {
        public Task<TokenPairDTO> IssuePairAsync(User user, string role, ClientPlatform platform, CancellationToken ct = default) =>
            Task.FromResult(new TokenPairDTO
            {
                Token = "test-token",
                RefreshToken = "test-refresh",
                AccessTokenExpiresAt = DateTime.UtcNow.AddMinutes(15),
                RefreshTokenExpiresAt = DateTime.UtcNow.AddDays(7)
            });

        public Task<BaseResponse<TokenPairDTO>> RefreshAsync(string refreshToken, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task RevokeAsync(string refreshToken, CancellationToken ct = default) => Task.CompletedTask;

        public Task RevokeAllForUserAsync(Guid userId, CancellationToken ct = default) => Task.CompletedTask;
    }
}
