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
    public interface IAuthServices
    {
        Task<BaseResponse<LoginResDTO>> Login(LoginReqDTO form);
        Task<BaseResponse<string>> Register(RegisterDTO form);
        Task<BaseResponse<LoginResDTO>> VerifyOTP(OTPVerificationDTO form);
        Task<BaseResponse<string>> SendOTP(string phoneNumber, OtpDeliveryChannel channel);

        Task<BaseResponse<string>> ForgetPassword(ForgetPasswordDTO dto);
        Task<BaseResponse<string>> VerifyForgetPassword(ForgetPasswordVerifyDTO dto);
        Task<BaseResponse<Guid>> InternalRegister(RegisterDTO form, string role);
    }

    public class AuthService : IAuthServices
    {
        // A correct password is never enough on its own - every login must also clear an OTP
        // challenge sent to the account's phone number (2FA), regardless of prior activation.
        private const int OtpVerificationRequiredCode = 222;

        private readonly AppData _context;
        private readonly UserManager<User> _userManager;
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly IOTPServices _otp;
        private readonly ITokenService _tokenService;

        public AuthService(
            AppData context,
            UserManager<User> userManager,
            RoleManager<ApplicationRole> roleManager,
            IOTPServices otp,
            ITokenService tokenService)
        {
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
            _otp = otp;
            _tokenService = tokenService;
        }

        public async Task<BaseResponse<LoginResDTO>> Login(LoginReqDTO form)
        {
            if (form is null || (string.IsNullOrWhiteSpace(form.Username) && string.IsNullOrWhiteSpace(form.phoneNumber)))
                return BaseResponse<LoginResDTO>.Fail("Username or phone number is required.", 400);

            
            var user = await _userManager.Users
                .FirstOrDefaultAsync(u =>
                    (form.Username != null && u.UserName == form.Username) ||
                    (form.phoneNumber != null && u.PhoneNumber == form.phoneNumber));

            // Keep the response deliberately generic to avoid account enumeration.
            if (user is null || await _userManager.IsLockedOutAsync(user))
                return BaseResponse<LoginResDTO>.Fail("Invalid Credentials", 401);

            if (!await _userManager.CheckPasswordAsync(user, form.Password))
            {
                await _userManager.AccessFailedAsync(user);
                return BaseResponse<LoginResDTO>.Fail("Invalid Credentials", 401);
            }

            await _userManager.ResetAccessFailedCountAsync(user);
            var formattedPhoneNumber = "964" + user.PhoneNumber;
            
            var otpResult = await _otp.GenerateAndSendOtpAsync(formattedPhoneNumber ?? string.Empty, form.OtpChannel);
            if (!otpResult.IsSuccess)
                return BaseResponse<LoginResDTO>.Fail(
                    otpResult.Message ?? "Failed to send verification code.",
                    otpResult.StateCode);

            return BaseResponse<LoginResDTO>.Fail(user.PhoneNumber ?? string.Empty, OtpVerificationRequiredCode);
        }

        public async Task<BaseResponse<string>> Register(RegisterDTO form)
        {
            var user = new User
            {
                UserName = form.Username,
                PhoneNumber = form.PhoneNumber,
                Email = form.Email,
                FullName = form.FullName,
            };

            var createError = await TryCreateUserAsync(user, form.Password, Roles.User);
            if (createError is not null)
                return BaseResponse<string>.Fail(createError, 400);

            var otpResult = await _otp.GenerateAndSendOtpAsync(user.PhoneNumber, form.OtpChannel);
            var message = otpResult.IsSuccess
                ? $"Registration complete. {otpResult.Message}"
                : "Registration complete, but we couldn't send a verification code. Please request a new one.";

            return BaseResponse<string>.Success(user.PhoneNumber, message);
        }

        public async Task<BaseResponse<LoginResDTO>> VerifyOTP(OTPVerificationDTO form)
        {
            // Verify the code before looking up the user - a code can only be valid for a phone
            // number that actually received it, so this can't be used to probe for account
            // existence (M-10). The old "User not found" check ran first and leaked exactly that.
            var formattedPhoneNumber = "964" + form.PhoneNumber;

            var verification = await _otp.VerifyOtpAsync(formattedPhoneNumber, form.OTPCode);
            if (!verification.IsSuccess)
                return BaseResponse<LoginResDTO>.Fail(verification.Message ?? "Invalid or expired OTP", verification.StateCode);

            var user = await _userManager.Users.FirstOrDefaultAsync(x => x.PhoneNumber == form.PhoneNumber);
            if (user == null)
                return BaseResponse<LoginResDTO>.Fail("Invalid or expired OTP", verification.StateCode);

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
            if (role == "Customer")
                return BaseResponse<LoginResDTO>.Fail("Invalid Creds", 401);

            return await IssueLoginResponseAsync(user, role, "Verification complete");
        }

        public async Task<BaseResponse<string>> SendOTP(string phoneNumber, OtpDeliveryChannel channel)
        {
            var user = await _userManager.Users.FirstOrDefaultAsync(x => x.PhoneNumber == phoneNumber);

            // Never disclose that a phone number has no account here (M-10) - fake the same
            // success shape a real send would return instead of sending anything.
            if (user == null)
                return BaseResponse<string>.Success(phoneNumber, $"Verification code sent via {channel}");

            if (user.IsOTPActivated)
                return BaseResponse<string>.Fail("OTP is already activated for this user", 400);

            return await _otp.GenerateAndSendOtpAsync(phoneNumber, channel);
        }

        public async Task<BaseResponse<string>> ForgetPassword(ForgetPasswordDTO dto)
        {
            var user = await _userManager.Users.FirstOrDefaultAsync(x => x.PhoneNumber == dto.PhoneNumber);

            // Same reasoning as SendOTP: only send a real code when the account exists, but
            // return an identical response either way so the caller can't enumerate accounts.
            if (user == null)
                return BaseResponse<string>.Success(dto.PhoneNumber, $"Verification code sent via {dto.OtpChannel}");

            return await _otp.GenerateAndSendOtpAsync(dto.PhoneNumber, dto.OtpChannel);
        }

        public async Task<BaseResponse<string>> VerifyForgetPassword(ForgetPasswordVerifyDTO dto)
        {
            // Verify first, look up the user second - see VerifyOTP above for why (M-10).
            var verification = await _otp.VerifyOtpAsync(dto.PhoneNumber, dto.OTPCode);
            if (!verification.IsSuccess)
                return BaseResponse<string>.Fail(verification.Message ?? "Invalid or expired OTP", verification.StateCode);

            var user = await _userManager.Users.FirstOrDefaultAsync(x => x.PhoneNumber == dto.PhoneNumber);
            if (user == null)
                return BaseResponse<string>.Fail("Invalid or expired OTP", verification.StateCode);

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var resetResult = await _userManager.ResetPasswordAsync(user, token, dto.NewPassword);

            if (!resetResult.Succeeded)
            {
                var errors = string.Join(", ", resetResult.Errors.Select(e => e.Description));
                return BaseResponse<string>.Fail("Password reset failed: " + errors, 400);
            }

            // A password reset must not leave old sessions alive.
            await _tokenService.RevokeAllForUserAsync(user.Id);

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

            var createError = await TryCreateUserAsync(user, form.Password, role);
            if (createError is not null)
                return BaseResponse<Guid>.Fail(createError, 400);

            await _otp.GenerateAndSendOtpAsync(user.PhoneNumber, form.OtpChannel);

            return BaseResponse<Guid>.Success(user.Id, "Registration complete", 200);
        }

        private async Task<string?> TryCreateUserAsync(User user, string password, string role)
        {
            if (await _userManager.Users.AnyAsync(existingUser => existingUser.PhoneNumber == user.PhoneNumber))
                return "Phone number already exists.";

            try
            {
                var result = await _userManager.CreateAsync(user, password);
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

        private async Task<BaseResponse<LoginResDTO>> IssueLoginResponseAsync(User user, string role, string successMessage)
        {
            var pair = await _tokenService.IssuePairAsync(user, role, ClientPlatform.Web);
            var permissions = await GetPermissionsAsync(role);

            var response = new LoginResDTO
            {
                Token = pair.Token,
                RefreshToken = pair.RefreshToken,
                AccessTokenExpiresAt = pair.AccessTokenExpiresAt,
                RefreshTokenExpiresAt = pair.RefreshTokenExpiresAt,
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
