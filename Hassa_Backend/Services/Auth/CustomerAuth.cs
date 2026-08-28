using Hassa_Backend.Data;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Auth;
using Hassa_Backend.Models.DTOs.Auth.OTP;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services.Auth
{
    public interface ICustomerAuthServices
    {

        Task<BaseResponse<string>> SendOTP(string phoneNumber, OtpDeliveryChannel channel);
        Task<BaseResponse<string>> Login(string phoneNumber, OtpDeliveryChannel channel);
        Task<BaseResponse<LoginResDTO>> LoginVerify(CustomerLogin dto);

        Task<BaseResponse<LoginResDTO>> Register(CustomerRegistration dto);

        Task<BaseResponse<Guid>> InternalRegister(RegisterDTO form, string role);
    }

    public class CustomerAuthService : ICustomerAuthServices
    {
        private const string JwtIssuer = "store.hassa.net";
        private const int JwtExpiryDays = 1;
        private const int AccountNotVerifiedCode = 222;

        private readonly AppData _context;
        private readonly UserManager<User> _userManager;
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly IOTPServices _otp;

        public CustomerAuthService(
            AppData context,
            UserManager<User> userManager,
            RoleManager<ApplicationRole> roleManager,
            IOTPServices otp)
        {
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
            _otp = otp;
        }

        public async Task<BaseResponse<string>> Login(string phoneNumber, OtpDeliveryChannel channel)
        {
            var formattedPhoneNumber = "964" + phoneNumber;
            var user = await _userManager.Users.FirstOrDefaultAsync(u => u.PhoneNumber == phoneNumber);
            if (user == null)
            {
                var otpResult1 = await _otp.GenerateAndSendOtpAsync(formattedPhoneNumber, channel);

                var message1 = otpResult1.IsSuccess
                    ? $"Phone number not registered. {otpResult1.Message}"
                    : "Phone number not registered, but we couldn't send a verification code. Please request a new one.";

                return BaseResponse<string>.Fail(message1, 215);

            }

            var otpResult = await _otp.GenerateAndSendOtpAsync(formattedPhoneNumber, channel);
            if (!otpResult.IsSuccess)
                return BaseResponse<string>.Fail(otpResult.Message ?? "Failed to send verification code. Please try again later.", 400);

            return BaseResponse<string>.Success(otpResult.Message ?? "Verification code sent.");
        }
        public async Task<BaseResponse<LoginResDTO>> LoginVerify(CustomerLogin dto)
        {
            var formattedPhoneNumber = "964" + dto.PhoneNumber;

            if (!dto.IsAuth)
            {
                return BaseResponse<LoginResDTO>.Fail(
                    "Unregistered customers must submit the verification code with the registration request.",
                    StatusCodes.Status400BadRequest);
            }
            var user = await _userManager.Users.FirstOrDefaultAsync(u => u.PhoneNumber == dto.PhoneNumber);
            if (user == null)
            {
                return BaseResponse<LoginResDTO>.Fail("User Not Found", 400);
            }
            var role = (await _userManager.GetRolesAsync(user)).FirstOrDefault();

            var verification1 = await _otp.VerifyOtpAsync(formattedPhoneNumber, dto.Code);
            if (!verification1.IsSuccess)
                return BaseResponse<LoginResDTO>.Fail(verification1.Message ?? "Invalid or expired OTP", 401);


            return await IssueLoginResponseAsync(user, role, "Login Successful", dto.Platform);

        }


        public async Task<BaseResponse<LoginResDTO>> Register(CustomerRegistration dto)
        {
            var verification = await _otp.VerifyOtpAsync("964" + dto.PhoneNumber, dto.OtpCode);
            if (!verification.IsSuccess)
                return BaseResponse<LoginResDTO>.Fail(
                    verification.Message ?? "Invalid or expired verification code.",
                    StatusCodes.Status401Unauthorized);

            var user = new User
            {
                UserName = dto.PhoneNumber,
                PhoneNumber = dto.PhoneNumber,
                FullName = dto.Name,
                Gender = dto.Gender,
                Email = dto.Email,
            };
            var roleExists = await _roleManager.RoleExistsAsync(Roles.Customer);
            if (!roleExists)
            {
                return BaseResponse<LoginResDTO>.Fail($"Role '{Roles.Customer}' does not exist.", 400);
            }
            var createError = await TryCreateUserAsync(user, Roles.Customer);
            if (createError is not null)
                return BaseResponse<LoginResDTO>.Fail(createError, 400);
            var role = (await _userManager.GetRolesAsync(user)).FirstOrDefault();


            return await IssueLoginResponseAsync(user, role, "Login Successful", dto.Platform);

        }

        public async Task<BaseResponse<LoginResDTO>> VerifyOTP(OTPVerificationDTO form)
        {
            var user = await _userManager.Users.FirstOrDefaultAsync(x => x.PhoneNumber == form.PhoneNumber);
            if (user == null)
                return BaseResponse<LoginResDTO>.Fail("User not found", 404);

            var verification = await _otp.VerifyOtpAsync(form.PhoneNumber, form.OTPCode);
            if (!verification.IsSuccess)
                return BaseResponse<LoginResDTO>.Fail(verification.Message ?? "Invalid or expired OTP", verification.StateCode);

            if (!user.IsOTPActivated)
            {
                user.IsOTPActivated = true;
                var result = await _userManager.UpdateAsync(user);
                if (!result.Succeeded)
                {
                    var errorMsg = "Failed to update user: " + string.Join(", ", result.Errors.Select(e => e.Description));
                    return BaseResponse<LoginResDTO>.Fail(errorMsg, 400);
                }
            }

            var role = (await _userManager.GetRolesAsync(user)).FirstOrDefault() ?? Roles.User;

            return await IssueLoginResponseAsync(user, role, "Verification complete", form.Platform);
        }

        public async Task<BaseResponse<string>> SendOTP(string phoneNumber, OtpDeliveryChannel channel)
        {
            var user = await _userManager.Users.FirstOrDefaultAsync(x => x.PhoneNumber == phoneNumber);
            if (user == null)
                return BaseResponse<string>.Fail("User not found", 404);

            if (user.IsOTPActivated)
                return BaseResponse<string>.Fail("OTP is already activated for this user", 400);

            return await _otp.GenerateAndSendOtpAsync(phoneNumber, channel);
        }

        public async Task<BaseResponse<string>> ForgetPassword(ForgetPasswordDTO dto)
        {
            var user = await _userManager.Users.FirstOrDefaultAsync(x => x.PhoneNumber == dto.PhoneNumber);
            if (user == null)
                return BaseResponse<string>.Fail("User not found", 404);

            return await _otp.GenerateAndSendOtpAsync(dto.PhoneNumber, dto.OtpChannel);
        }

        public async Task<BaseResponse<string>> VerifyForgetPassword(ForgetPasswordVerifyDTO dto)
        {
            var user = await _userManager.Users.FirstOrDefaultAsync(x => x.PhoneNumber == dto.PhoneNumber);
            if (user == null)
                return BaseResponse<string>.Fail("User not found", 404);

            var verification = await _otp.VerifyOtpAsync(dto.PhoneNumber, dto.OTPCode);
            if (!verification.IsSuccess)
                return BaseResponse<string>.Fail(verification.Message ?? "Invalid or expired OTP", verification.StateCode);

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var resetResult = await _userManager.ResetPasswordAsync(user, token, dto.NewPassword);

            if (!resetResult.Succeeded)
            {
                var errors = string.Join(", ", resetResult.Errors.Select(e => e.Description));
                return BaseResponse<string>.Fail("Password reset failed: " + errors, 400);
            }

            return BaseResponse<string>.Success("Password updated successfully", "Success", 200);
        }

        public async Task<BaseResponse<Guid>> InternalRegister(RegisterDTO form, string role)
        {
            var user = new User
            {
                UserName = form.Username,
                PhoneNumber = form.PhoneNumber,
                Email = form.Email,
                FullName = form.FullName,
            };

            var createError = await TryCreateUserAsync(user, role);
            if (createError is not null)
                return BaseResponse<Guid>.Fail(createError, 400);

            await _otp.GenerateAndSendOtpAsync(user.PhoneNumber, form.OtpChannel);

            return BaseResponse<Guid>.Success(user.Id, "Registration complete", 200);
        }

        private async Task<string?> TryCreateUserAsync(User user, string role)
        {
            if (await _userManager.Users.AnyAsync(existingUser => existingUser.PhoneNumber == user.PhoneNumber))
                return "Phone number already exists.";

            try
            {
                var result = await _userManager.CreateAsync(user);
                if (!result.Succeeded)
                    return "User registration failed: " + string.Join("; ", result.Errors.Select(e => e.Description));
            }
            catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
            {
                return "Phone number already exists.";
            }

            var roleExists = await _roleManager.RoleExistsAsync(role);
            if (!roleExists)
                return $"Role '{role}' does not exist.";

            var addRoleResult = await _userManager.AddToRoleAsync(user, role);
            if (!addRoleResult.Succeeded)
                return "Failed to assign role: " + string.Join(", ", addRoleResult.Errors.Select(e => e.Description));

            return null;
        }

        private async Task<BaseResponse<LoginResDTO>> IssueLoginResponseAsync(User user, string role, string successMessage, ClientPlatform platform)
        {
            var secretKey = ConfigProvider.config["Jwt:SecretKey"];
            if (string.IsNullOrWhiteSpace(secretKey))
                return BaseResponse<LoginResDTO>.Fail("Server configuration error", 500);

            var token = JwtToken.GenToken(user.Id, role, JwtIssuer, JwtExpiryDays, secretKey, platform);
            var permissions = await GetPermissionsAsync(role);

            var response = new LoginResDTO
            {
                Token = token,
                Id = user.Id,
                Username = user.UserName ?? string.Empty,
                FullName = user.FullName,
                Role = role,
                Email = user.Email ?? string.Empty,
                Permissions = permissions
            };

            return BaseResponse<LoginResDTO>.Success(response, successMessage);
        }

        private async Task<List<string>> GetPermissionsAsync(string role)
        {
            var roleEntity = await _context.Roles
                .Include(r => r.RolePermissions)
                .ThenInclude(rp => rp.Permission)
                .FirstOrDefaultAsync(r => r.Name == role);

            return roleEntity?.RolePermissions?
                .Where(rp => rp.Permission != null)
                .Select(rp => rp.Permission!.FullName)
                .ToList() ?? [];
        }
    }
}
