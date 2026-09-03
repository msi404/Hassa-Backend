namespace Hassa_Backend.Models.DTOs.Auth
{
    public class LoginResDTO
    {
        public string Token { get; set; }

        /// <summary>Opaque, rotating refresh token. Store securely (Keychain/Keystore on mobile, memory on web) and exchange it at /api/{auth|customerauth}/refresh before the access token expires.</summary>
        public string RefreshToken { get; set; }

        /// <summary>UTC instant the access token (<see cref="Token"/>) stops being valid.</summary>
        public DateTime AccessTokenExpiresAt { get; set; }

        /// <summary>UTC instant the current refresh token stops being valid if unused.</summary>
        public DateTime RefreshTokenExpiresAt { get; set; }

        public Guid Id { get; set; }
        public string Username { get; set; }
        public string FullName { get; set; }
        public string Role { get; set; }
        public string Email { get; set; }

        public List<string>? Permissions { get; set; }


    }
}
