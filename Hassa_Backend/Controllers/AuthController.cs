using Hassa_Backend.Models.DTOs.Auth;
using Hassa_Backend.Models.DTOs.Auth.OTP;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.Enums;
using Hassa_Backend.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;

namespace Hassa_Backend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [EnableRateLimiting("authentication")]
    [AllowAnonymous]
    public class AuthController : ControllerBase
    {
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
/*
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterDTO form)
        {
            var response = await _authServices.Register(form);
            return StatusCode(response.StateCode, response);
        }


        [HttpPost("verify-otp")]
        public async Task<IActionResult> VerifyOTP([FromBody] OTPVerificationDTO form)
        {
            var response = await _authServices.VerifyOTP(form);
            return StatusCode(response.StateCode, response);
        }*/

        [HttpPost("refresh")]
        public async Task<IActionResult> Refresh([FromBody] RefreshRequestDTO form)
        {
            var response = await _tokenService.RefreshAsync(form.RefreshToken);
            return StatusCode(response.StateCode, response);
        }

        [HttpPost("logout")]
        public async Task<IActionResult> Logout([FromBody] RefreshRequestDTO form)
        {
            await _tokenService.RevokeAsync(form.RefreshToken);
            return Ok(BaseResponse<string>.Success("Signed out.", "Success", StatusCodes.Status200OK));
        }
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
