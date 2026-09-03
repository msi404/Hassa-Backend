using System.ComponentModel.DataAnnotations;

namespace Hassa_Backend.Models.DTOs.Auth
{
    /// <summary>Body for the refresh and logout endpoints.</summary>
    public class RefreshRequestDTO
    {
        [Required(ErrorMessage = "Refresh token is required.")]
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
