using Microsoft.AspNetCore.Mvc;
using Hassa_Backend.Models.DTOs.Auth;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;

namespace Hassa_Backend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [EnableRateLimiting("authentication")]
    [AllowAnonymous]

    public class CustomerAuthController : ControllerBase
    {
        private readonly ICustomerAuthServices _services;
        private readonly ITokenService _tokenService;
        public CustomerAuthController(ICustomerAuthServices services, ITokenService tokenService)
        {
            _services = services;
            _tokenService = tokenService;
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] CustomerLoginRequest form)
        {
            var result = await _services.Login(form.PhoneNumber, form.OtpChannel);
            return StatusCode(result.StateCode, result);
        }

        [HttpPost("login/verify")]
        public async Task<IActionResult> LoginVerify([FromBody] CustomerLogin dto)
        {
            var result = await _services.LoginVerify(dto);
            return StatusCode(result.StateCode, result);
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] CustomerRegistration dto)
        {
            var result = await _services.Register(dto);
            return StatusCode(result.StateCode, result);
        }

        [HttpPost("refresh")]
        public async Task<IActionResult> Refresh([FromBody] RefreshRequestDTO form)
        {
            var result = await _tokenService.RefreshAsync(form.RefreshToken);
            return StatusCode(result.StateCode, result);
        }

        [HttpPost("logout")]
        public async Task<IActionResult> Logout([FromBody] RefreshRequestDTO form)
        {
            await _tokenService.RevokeAsync(form.RefreshToken);
            return Ok(BaseResponse<string>.Success("Signed out.", "Success", StatusCodes.Status200OK));
        }
    }
}
