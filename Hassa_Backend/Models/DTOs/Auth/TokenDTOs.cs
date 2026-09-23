namespace Hassa_Backend.Models.DTOs.Auth
{
    /// <summary>
    /// Body for the customer refresh and logout endpoints. Only mobile clients send it - the web
    /// store's refresh token comes from the HttpOnly cookie instead (M-17), so it is optional here
    /// and a missing token is rejected by TokenService rather than model validation.
    /// </summary>
    public class RefreshRequestDTO
    {
        public string RefreshToken { get; set; } = string.Empty;
    }

    /// <summary>A freshly minted access + refresh token pair.</summary>
    public class TokenPairDTO
    {
        public string Token { get; set; } = string.Empty;
        public string RefreshToken { get; set; } = string.Empty;
        public DateTime AccessTokenExpiresAt { get; set; }
        public DateTime RefreshTokenExpiresAt { get; set; }
    }
}
