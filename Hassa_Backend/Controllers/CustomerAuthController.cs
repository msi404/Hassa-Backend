using Microsoft.AspNetCore.Mvc;
using Hassa_Backend.Models.DTOs.Auth;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;

namespace Hassa_Backend.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [EnableRateLimiting("authentication")]
    [AllowAnonymous]
    // M-17: the web store's refresh token travels only as an HttpOnly cookie (never JS-readable),
    // which needs credentialed CORS for the store origin(s) - see the "StoreAuth" policy. The
    // mobile app shares these endpoints and keeps receiving/sending the token in the JSON body.
    [EnableCors("StoreAuth")]
    public class CustomerAuthController : ControllerBase
    {
        // Distinct from the dashboard's "hassa_refresh_token" (AuthController): both live on the
        // same API host under Path=/api, so sharing a name would let a staff member's store and
        // dashboard sessions overwrite each other.
        private const string RefreshCookieName = "hassa_customer_refresh";

        private readonly ICustomerAuthServices _services;
        private readonly ITokenService _tokenService;
        private readonly IConfiguration _config;

        public CustomerAuthController(ICustomerAuthServices services, ITokenService tokenService, IConfiguration config)
        {
            _services = services;
            _tokenService = tokenService;
            _config = config;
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
            IssueRefreshCookieAndRedactBody(result);
            return StatusCode(result.StateCode, result);
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] CustomerRegistration dto)
        {
            var result = await _services.Register(dto);
            IssueRefreshCookieAndRedactBody(result);
            return StatusCode(result.StateCode, result);
        }

        // Web store: no body, token read from the cookie. Mobile: token in the body as before.
        [HttpPost("refresh")]
        public async Task<IActionResult> Refresh(
            [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RefreshRequestDTO? form)
        {
            var result = await _tokenService.RefreshAsync(ResolveRefreshToken(form));
            IssueRefreshCookieAndRedactBody(result);
            return StatusCode(result.StateCode, result);
        }

        [HttpPost("logout")]
        public async Task<IActionResult> Logout(
            [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RefreshRequestDTO? form)
        {
            await _tokenService.RevokeAsync(ResolveRefreshToken(form));

            if (IsStoreBrowserRequest())
                DeleteRefreshCookie();

            return Ok(BaseResponse<string>.Success("Signed out.", "Success", StatusCodes.Status200OK));
        }

        // The cookie wins when present. The body is still accepted as a fallback so mobile keeps
        // working and web sessions issued before M-17 (token held by JS) migrate into the cookie on
        // their next refresh instead of being logged out.
        private string ResolveRefreshToken(RefreshRequestDTO? form)
        {
            var cookieToken = Request.Cookies[RefreshCookieName];
            return !string.IsNullOrEmpty(cookieToken) ? cookieToken : form?.RefreshToken ?? string.Empty;
        }

        // A browser always sends Origin on these cross-origin POSTs; the native mobile app never
        // does. Only an allowlisted store origin (Cors:StoreOrigins) gets the cookie treatment, so
        // an unset allowlist leaves every client on the old body-token behavior.
        private bool IsStoreBrowserRequest()
        {
            var origin = Request.Headers.Origin.ToString();
            if (string.IsNullOrEmpty(origin))
                return false;

            var storeOrigins = _config.GetSection("Cors:StoreOrigins").Get<string[]>() ?? [];
            return storeOrigins.Any(o => string.Equals(o.TrimEnd('/'), origin, StringComparison.OrdinalIgnoreCase));
        }

        // Login/verify, register and refresh all mint a token pair carried in a BaseResponse<T>
        // whose T (LoginResDTO or TokenPairDTO) has a RefreshToken property. For the web store,
        // route it into the HttpOnly cookie and blank the body field so it is never reachable from
        // JS (M-17). CustomerAuth:ReturnRefreshTokenInBody=true keeps the body copy too - only for
        // the rollout window while the old store frontend (which reads it from the body) is live.
        private void IssueRefreshCookieAndRedactBody<T>(BaseResponse<T> response) where T : class
        {
            if (!response.IsSuccess || response.Data is null || !IsStoreBrowserRequest())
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

            if (_config.GetValue<bool>("CustomerAuth:ReturnRefreshTokenInBody"))
                return;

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
            Response.Cookies.Delete(RefreshCookieName, new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = "/api"
            });
    }
}
