using Hassa_Backend.Models.Enums;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace Hassa_Backend.Helpers;

public static class JwtToken
{
    public const string ClientPlatformClaimType = "platform";

    public static string GenToken(Guid userId, string role, string issuer, string audience, TimeSpan lifetime, string secretKey, ClientPlatform platform)
    {
        if (string.IsNullOrWhiteSpace(secretKey))
            throw new ArgumentException("JWT secret key is missing.", nameof(secretKey));

        byte[] bytes = Encoding.ASCII.GetBytes(secretKey);
        var jwtSecurityTokenHandler = new JwtSecurityTokenHandler();
        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Subject = new ClaimsIdentity(new List<Claim>
    {
        new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
        new Claim(ClaimTypes.Role, role),
        new Claim(ClientPlatformClaimType, platform.ToString())
    }),
            Expires = DateTime.UtcNow.Add(lifetime),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(bytes),
                SecurityAlgorithms.HmacSha512Signature)
        };

        SecurityToken token = jwtSecurityTokenHandler.CreateToken(tokenDescriptor);
        return jwtSecurityTokenHandler.WriteToken(token);
    }

}
