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

        Task<BaseResponse<string>> Login(string phoneNumber, OtpDeliveryChannel channel);
        Task<BaseResponse<LoginResDTO>> LoginVerify(CustomerLogin dto);

        Task<BaseResponse<LoginResDTO>> Register(CustomerRegistration dto);

        Task<BaseResponse<Guid>> InternalRegister(RegisterDTO form, string role);
        Task<BaseResponse<bool>> VerifyOTP(OTPVerificationDTO form);
    }

    public class CustomerAuthService : ICustomerAuthServices
    {
        private const int AccountNotVerifiedCode = 222;

        private readonly AppData _context;
        private readonly UserManager<User> _userManager;
        private readonly RoleManager<ApplicationRole> _roleManager;
        private readonly IOTPServices _otp;
        private readonly ITokenService _tokenService;

        public CustomerAuthService(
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

        public async Task<BaseResponse<string>> Login(string phoneNumber, OtpDeliveryChannel channel)
        {
            var formattedPhoneNumber = "964" + phoneNumber;
            var user = await _userManager.Users.FirstOrDefaultAsync(u => u.PhoneNumber == phoneNumber);
            if (user == null)
            {
                var otpResult1 = await _otp.GenerateAndSendOtpAsync(formattedPhoneNumber, channel);

                var message1 = otpResult1.IsSuccess
                    ? $"OK"
                    : " we couldn't send a verification code. Please request a new one.";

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
                var verification = await _otp.VerifyOtpNoDeleteAsync(formattedPhoneNumber, dto.Code);
                if (!verification.IsSuccess)
                    return BaseResponse<LoginResDTO>.Fail(verification.Message ?? "Invalid or expired OTP", verification.StateCode);

                return BaseResponse<LoginResDTO>.Fail("OTP Verified", 215);

            }
            var user = await _userManager.Users.FirstOrDefaultAsync(u => u.PhoneNumber == dto.PhoneNumber);

            // Verify the code before revealing anything about the account (M-24, same idea as M-10
            // in AuthService.VerifyOTP). For unknown numbers the code is checked without being
            // consumed, so the client can still use it on /register exactly as before.
            var verification1 = user == null
                ? await _otp.VerifyOtpNoDeleteAsync(formattedPhoneNumber, dto.Code)
                : await _otp.VerifyOtpAsync(formattedPhoneNumber, dto.Code);
            if (!verification1.IsSuccess)
                return BaseResponse<LoginResDTO>.Fail(verification1.Message ?? "Invalid or expired OTP", 401);

            if (user == null)
                return BaseResponse<LoginResDTO>.Fail("Invalid or expired OTP", 400);

            var role = (await _userManager.GetRolesAsync(user)).FirstOrDefault();
            if (role != Roles.Customer)
                return BaseResponse<LoginResDTO>.Fail("Invalid Creds", 401);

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
                IsOTPActivated = true
            };
            var roleExists = await _roleManager.RoleExistsAsync(Roles.Customer);
            if (!roleExists)
            {
                return BaseResponse<LoginResDTO>.Fail($"Err", 400);
            }
            var createError = await TryCreateUserAsync(user, Roles.Customer);
            if (createError is not null)
                return BaseResponse<LoginResDTO>.Fail(createError, 400);
            var role = (await _userManager.GetRolesAsync(user)).FirstOrDefault();


            return await IssueLoginResponseAsync(user, role, "Login Successful", dto.Platform);

        }

        public async Task<BaseResponse<bool>> VerifyOTP(OTPVerificationDTO form)
        {
            var formattedPhoneNumber = "964" + form.PhoneNumber;
            var verification = await _otp.VerifyOtpAsync(formattedPhoneNumber, form.OTPCode);
            if (!verification.IsSuccess)
                return BaseResponse<bool>.Fail(verification.Message ?? "Invalid or expired OTP", verification.StateCode);
            
            return BaseResponse<bool>.Success(true);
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
                    return "User registration failed";
            }
            catch (DbUpdateException ex) when (ex.InnerException is Npgsql.PostgresException { SqlState: "23505" })
            {
                return "Phone number already exists.";
            }

            var roleExists = await _roleManager.RoleExistsAsync(role);
            if (!roleExists)
                return $"Role does not exist.";

            var addRoleResult = await _userManager.AddToRoleAsync(user, role);
            if (!addRoleResult.Succeeded)
                return "Failed to assign role: ";

            return null;
        }

        private async Task<BaseResponse<LoginResDTO>> IssueLoginResponseAsync(User user, string role, string successMessage, ClientPlatform platform)
        {
            var pair = await _tokenService.IssuePairAsync(user, role, platform);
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
