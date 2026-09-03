using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities.UserManagment
{
    /// <summary>
    /// A single issued refresh token. The raw token value is never stored - only a
    /// SHA-256 hash of it - so a database leak cannot be replayed against the API.
    /// Tokens are rotated on every use: <see cref="RevokedAt"/> is stamped and a new
    /// row is created that shares the same <see cref="FamilyId"/>. Presenting a token
    /// that is already revoked is treated as replay/theft and revokes the whole family.
    /// </summary>
    public class RefreshToken
    {
        public Guid Id { get; set; }

        public Guid UserId { get; set; }
        public User? User { get; set; }

        /// <summary>SHA-256 hex digest of the raw token. Unique.</summary>
        public string TokenHash { get; set; } = string.Empty;

        /// <summary>Shared by every token rotated from the same original login. Used for reuse detection.</summary>
        public Guid FamilyId { get; set; }

        /// <summary>Platform the login originated from, so a rotated access token keeps the same platform claim.</summary>
        public ClientPlatform Platform { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }

        /// <summary>Set when the token is rotated away or explicitly revoked (logout / password reset).</summary>
        public DateTime? RevokedAt { get; set; }

        /// <summary>Hash of the token that replaced this one on rotation.</summary>
        public string? ReplacedByTokenHash { get; set; }

        public string? CreatedByIp { get; set; }

        public bool IsActive => RevokedAt is null && ExpiresAt > DateTime.UtcNow;
    }
}
