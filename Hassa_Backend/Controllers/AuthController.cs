using Hassa_Backend.Models.DTOs.Auth;
using Hassa_Backend.Models.DTOs.Auth.OTP;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [EnableRateLimiting("authentication")]
    [AllowAnonymous]
    // H-47: this controller issues/consumes the dashboard's refresh token, which now travels only
    // as an HttpOnly cookie instead of the JSON body - that requires the browser to send
    // credentials cross-origin, which the app-wide "AllowAll" (AllowAnyOrigin) policy can't do by
    // spec. This opts the controller out of "AllowAll" into an explicit, credentialed allowlist
    // (Cors:DashboardOrigins) instead.
    [EnableCors("DashboardAuth")]
    public class AuthController : ControllerBase
    {
        // Never renamed/reused for anything else: Path scopes it to /api/* only, and it is never
        // put in a JSON response body - only Set-Cookie. See SetRefreshCookie/DeleteRefreshCookie.
        private const string RefreshCookieName = "hassa_refresh_token";

        private readonly IAuthServices _authServices;
        private readonly ITokenService _tokenService;

        public AuthController(IAuthServices authServices, ITokenService tokenService)
        {
            _authServices = authServices;
            _tokenService = tokenService;
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginReqDTO form)
        {
            var response = await _authServices.Login(form);
            return StatusCode(response.StateCode, response);
        }
        [HttpPost("verify-otp")]
        public async Task<IActionResult> VerifyOTP([FromBody] OTPVerificationDTO form)
        {
            var response = await _authServices.VerifyOTP(form);
            IssueRefreshCookieAndRedactBody(response);
            return StatusCode(response.StateCode, response);
        }

/*
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterDTO form)
        {
            var response = await _authServices.Register(form);
            return StatusCode(response.StateCode, response);
        }*/

        [HttpPost("refresh")]
        public async Task<IActionResult> Refresh()
        {
            var refreshToken = Request.Cookies[RefreshCookieName] ?? string.Empty;
            var response = await _tokenService.RefreshAsync(refreshToken);
            IssueRefreshCookieAndRedactBody(response);
            return StatusCode(response.StateCode, response);
        }

        [HttpPost("logout")]
        public async Task<IActionResult> Logout()
        {
            var refreshToken = Request.Cookies[RefreshCookieName];
            if (!string.IsNullOrEmpty(refreshToken))
                await _tokenService.RevokeAsync(refreshToken);

            DeleteRefreshCookie();
            return Ok(BaseResponse<string>.Success("Signed out.", "Success", StatusCodes.Status200OK));
        }

        // Login/verify-otp and refresh both mint a token pair carried in a BaseResponse<T> whose T
        // (LoginResDTO or TokenPairDTO) has a RefreshToken property. Route it into the HttpOnly
        // cookie and blank the body field so the raw token is never reachable from JS (H-47).
        private void IssueRefreshCookieAndRedactBody<T>(BaseResponse<T> response) where T : class
        {
            if (!response.IsSuccess || response.Data is null)
                return;

            var (refreshToken, expiresAt) = response.Data switch
            {
                LoginResDTO login => (login.RefreshToken, login.RefreshTokenExpiresAt),
                TokenPairDTO pair => (pair.RefreshToken, pair.RefreshTokenExpiresAt),
                _ => (null, default)
            };

            if (string.IsNullOrEmpty(refreshToken))
                return;

            Response.Cookies.Append(RefreshCookieName, refreshToken, new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = "/api",
                Expires = new DateTimeOffset(expiresAt, TimeSpan.Zero)
            });

            switch (response.Data)
            {
                case LoginResDTO login:
                    login.RefreshToken = string.Empty;
                    break;
                case TokenPairDTO pair:
                    pair.RefreshToken = string.Empty;
                    break;
            }
        }

        private void DeleteRefreshCookie() =>
            Response.Cookies.Delete(RefreshCookieName, new CookieOptions { Path = "/api" });
/*
        [HttpPost("send-otp")]
        public async Task<IActionResult> SendOTP(
            [FromQuery] string phoneNumber,
            [FromQuery] OtpDeliveryChannel otpChannel)
        {
            var response = await _authServices.SendOTP(phoneNumber, otpChannel);
            return StatusCode(response.StateCode, response);
        }

        [HttpPost("forget-password")]
        public async Task<IActionResult> ForgetPassword([FromBody] ForgetPasswordDTO dto)
        {
            var response = await _authServices.ForgetPassword(dto);
            return StatusCode(response.StateCode, response);
        }

        [HttpPost("verify-forget-password")]
        public async Task<IActionResult> VerifyForgetPassword([FromBody] ForgetPasswordVerifyDTO dto)
        {
            var response = await _authServices.VerifyForgetPassword(dto);
            return StatusCode(response.StateCode, response);
        }*/
    }
}
