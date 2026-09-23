using System.Security.Cryptography;
using System.Text;
using Hassa_Backend.Data;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.DTOs.Auth;
using Hassa_Backend.Models.DTOs.Common;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services.Auth
{
    public interface ITokenService
    {
        /// <summary>Mints a new access token and opens a new refresh-token family for a fresh login.</summary>
        Task<TokenPairDTO> IssuePairAsync(User user, string role, ClientPlatform platform, CancellationToken ct = default);

        /// <summary>Validates and rotates a refresh token, returning a new pair. Replaying a spent token revokes the whole family.</summary>
        Task<BaseResponse<TokenPairDTO>> RefreshAsync(string refreshToken, CancellationToken ct = default);

        /// <summary>Revokes the session (family) the supplied refresh token belongs to. Used by logout.</summary>
        Task RevokeAsync(string refreshToken, CancellationToken ct = default);

        /// <summary>Revokes every active refresh token for a user. Used after a password reset.</summary>
        Task RevokeAllForUserAsync(Guid userId, CancellationToken ct = default);
    }

    public class TokenService : ITokenService
    {
        private const string JwtIssuer = "store.hassa.net";
        private const int DefaultAccessTokenMinutes = 60;
        private const int DefaultRefreshTokenDays = 60;

        private readonly AppData _db;
        private readonly UserManager<User> _userManager;
        private readonly IConfiguration _config;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public TokenService(
            AppData db,
            UserManager<User> userManager,
            IConfiguration config,
            IHttpContextAccessor httpContextAccessor)
        {
            _db = db;
            _userManager = userManager;
            _config = config;
            _httpContextAccessor = httpContextAccessor;
        }

        private TimeSpan AccessTokenLifetime =>
            TimeSpan.FromMinutes(_config.GetValue<int?>("Jwt:AccessTokenMinutes") ?? DefaultAccessTokenMinutes);

        private TimeSpan RefreshTokenLifetime =>
            TimeSpan.FromDays(_config.GetValue<int?>("Jwt:RefreshTokenDays") ?? DefaultRefreshTokenDays);

        public async Task<TokenPairDTO> IssuePairAsync(User user, string role, ClientPlatform platform, CancellationToken ct = default)
        {
            var now = DateTime.UtcNow;
            var raw = GenerateRawToken();

            var entity = new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                FamilyId = Guid.NewGuid(),
                TokenHash = Hash(raw),
                Platform = platform,
                CreatedAt = now,
                ExpiresAt = now.Add(RefreshTokenLifetime),
                CreatedByIp = CurrentIp()
            };

            _db.RefreshTokens.Add(entity);
            await _db.SaveChangesAsync(ct);

            return BuildPair(user.Id, role, platform, entity.ExpiresAt, raw);
        }

        public async Task<BaseResponse<TokenPairDTO>> RefreshAsync(string refreshToken, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
                return BaseResponse<TokenPairDTO>.Fail("Refresh token is required.", StatusCodes.Status400BadRequest);

            var hash = Hash(refreshToken);
            var now = DateTime.UtcNow;

            // A token's family never changes once issued, so this initial lookup is safe to do
            // without a lock - it only tells us which family to serialize on. Everything that
            // depends on RevokedAt (the actual replay/theft decision) is re-checked below, inside
            // a transaction holding that family's advisory lock, so two concurrent requests for
            // the same token can no longer both pass the check-then-act race and each walk away
            // with a valid pair (M-18). This changes no response, status code, or message.
            var familyId = await _db.RefreshTokens
                .Where(t => t.TokenHash == hash)
                .Select(t => (Guid?)t.FamilyId)
                .FirstOrDefaultAsync(ct);
            if (familyId is null)
                return BaseResponse<TokenPairDTO>.Fail("Invalid refresh token.", StatusCodes.Status401Unauthorized);

            await using var transaction = await _db.Database.BeginTransactionAsync(ct);
            try
            {
                var lockId = BitConverter.ToInt64(familyId.Value.ToByteArray(), 0);
                await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({lockId})", ct);

                var response = await RotateLockedAsync(hash, now, ct);

                await _db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return response;
            }
            catch
            {
                await transaction.RollbackAsync(ct);
                throw;
            }
        }

        /// Must only run inside a transaction already holding the token's family advisory lock.
        private async Task<BaseResponse<TokenPairDTO>> RotateLockedAsync(string hash, DateTime now, CancellationToken ct)
        {
            var existing = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
            if (existing is null)
                return BaseResponse<TokenPairDTO>.Fail("Invalid refresh token.", StatusCodes.Status401Unauthorized);

            // Replay of a token that was already rotated away or revoked: treat as theft
            // and take down every token in the family so neither party can continue.
            if (existing.RevokedAt is not null)
            {
                await RevokeFamilyAsync(existing.FamilyId, now, ct);
                return BaseResponse<TokenPairDTO>.Fail(
                    "This refresh token has already been used. The session has been revoked; please sign in again.",
                    StatusCodes.Status401Unauthorized);
            }

            if (existing.ExpiresAt <= now)
                return BaseResponse<TokenPairDTO>.Fail("Refresh token has expired. Please sign in again.", StatusCodes.Status401Unauthorized);

            var user = await _userManager.FindByIdAsync(existing.UserId.ToString());
            if (user is null)
            {
                await RevokeFamilyAsync(existing.FamilyId, now, ct);
                return BaseResponse<TokenPairDTO>.Fail("The account for this session no longer exists.", StatusCodes.Status401Unauthorized);
            }

            var role = (await _userManager.GetRolesAsync(user)).FirstOrDefault();
            if (string.IsNullOrEmpty(role))
            {
                await RevokeFamilyAsync(existing.FamilyId, now, ct);
                return BaseResponse<TokenPairDTO>.Fail("The account for this session has no assigned role.", StatusCodes.Status401Unauthorized);
            }

            var raw = GenerateRawToken();
            var replacement = new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = existing.UserId,
                FamilyId = existing.FamilyId,
                TokenHash = Hash(raw),
                Platform = existing.Platform,
                CreatedAt = now,
                ExpiresAt = now.Add(RefreshTokenLifetime),
                CreatedByIp = CurrentIp()
            };

            existing.RevokedAt = now;
            existing.ReplacedByTokenHash = replacement.TokenHash;
            _db.RefreshTokens.Add(replacement);

            return BaseResponse<TokenPairDTO>.Success(
                BuildPair(user.Id, role, existing.Platform, replacement.ExpiresAt, raw),
                "Token refreshed.");
        }

        public async Task RevokeAsync(string refreshToken, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(refreshToken))
                return;

            var hash = Hash(refreshToken);
            var token = await _db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
            if (token is null)
                return;

            // Kill the whole family so any already-rotated sibling is dead too.
            await RevokeFamilyAsync(token.FamilyId, DateTime.UtcNow, ct);
        }

        public async Task RevokeAllForUserAsync(Guid userId, CancellationToken ct = default)
        {
            var now = DateTime.UtcNow;
            await _db.RefreshTokens
                .Where(t => t.UserId == userId && t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
        }

        private Task RevokeFamilyAsync(Guid familyId, DateTime now, CancellationToken ct) =>
            _db.RefreshTokens
                .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);

        private TokenPairDTO BuildPair(Guid userId, string role, ClientPlatform platform, DateTime refreshExpiresAt, string rawRefreshToken)
        {
            var secretKey = _config["Jwt:SecretKey"]
                ?? throw new InvalidOperationException("Jwt:SecretKey is not configured.");

            var audience = _config["Jwt:Audience"]
                ?? throw new InvalidOperationException("Jwt:Audience is not configured.");

            var lifetime = AccessTokenLifetime;
            var accessToken = JwtToken.GenToken(userId, role, JwtIssuer, audience, lifetime, secretKey, platform);

            return new TokenPairDTO
            {
                Token = accessToken,
                RefreshToken = rawRefreshToken,
                AccessTokenExpiresAt = DateTime.UtcNow.Add(lifetime),
                RefreshTokenExpiresAt = refreshExpiresAt
            };
        }

        private string? CurrentIp() =>
            _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

        private static string GenerateRawToken()
        {
            Span<byte> bytes = stackalloc byte[32];
            RandomNumberGenerator.Fill(bytes);
            return Convert.ToBase64String(bytes);
        }

        private static string Hash(string raw) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
    }
}
