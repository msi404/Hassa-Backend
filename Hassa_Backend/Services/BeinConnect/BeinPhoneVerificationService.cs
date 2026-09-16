using System.Security.Cryptography;
using System.Text.Json;
using Hassa_Backend.Exceptions;
using Hassa_Backend.Models.BeinConnect;
using Microsoft.AspNetCore.DataProtection;

namespace Hassa_Backend.Services.BeinConnect;

public sealed class BeinPhoneVerificationService(IDataProtectionProvider dataProtectionProvider, TimeProvider clock)
{
    private readonly IDataProtector protector = dataProtectionProvider.CreateProtector(
        "Hassa_Backend.BeinConnect.PhoneVerification.v1");

    public BeinOtpVerificationResult Create(Guid userId, Guid orderItemId, string normalizedPhone)
    {
        var expiresAt = clock.GetUtcNow().AddMinutes(5);
        var payload = new VerificationProof(userId, orderItemId, normalizedPhone, expiresAt);
        return new BeinOtpVerificationResult
        {
            Verified = true,
            VerificationToken = protector.Protect(JsonSerializer.Serialize(payload)),
            ExpiresAt = expiresAt
        };
    }

    public void Validate(string token, Guid userId, Guid orderItemId, string normalizedPhone)
    {
        VerificationProof? proof;
        try
        {
            proof = JsonSerializer.Deserialize<VerificationProof>(protector.Unprotect(token));
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException)
        {
            throw InvalidProof();
        }

        if (proof is null || proof.UserId != userId || proof.OrderItemId != orderItemId ||
            proof.Phone != normalizedPhone || proof.ExpiresAt <= clock.GetUtcNow())
            throw InvalidProof();
    }

    private static BeinOtpException InvalidProof()
        => new("Phone verification proof is invalid or expired. Verify this phone again.", StatusCodes.Status400BadRequest);

    private sealed record VerificationProof(Guid UserId, Guid OrderItemId, string Phone, DateTimeOffset ExpiresAt);
}
