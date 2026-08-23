using System.Security.Cryptography;
using System.Text;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.UserManagment;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Enums;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services.Payments;

public sealed record DecryptedPaymentMethod(string Token, PaymentProvider Provider);

public interface IUserPaymentMethodService
{
    Task<IReadOnlyList<UserPaymentMethodDTO>> GetForUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<UserPaymentMethodStatusDTO> GetStatusAsync(Guid userId, Guid paymentMethodId, CancellationToken cancellationToken = default);
    Task SetDefaultAsync(Guid userId, Guid paymentMethodId, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid userId, Guid paymentMethodId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Encrypts and activates a verified provider token. When pendingPaymentMethodId is supplied,
    /// that setup row is completed in place; otherwise this records a token produced as a side
    /// effect of a paid order (for example, a Tabadul binding).
    /// Changes are staged in the current unit of work and are saved by the caller's transaction.
    /// </summary>
    Task<Guid> UpsertVerifiedTokenAsync(
        Guid userId,
        PaymentProvider provider,
        string? lastFour,
        string? cardBrand,
        string token,
        string? tokenType = null,
        DateTime? tokenExpiresAt = null,
        string? providerReference = null,
        Guid? pendingPaymentMethodId = null,
        CancellationToken cancellationToken = default);

    Task<DecryptedPaymentMethod> GetDecryptedTokenAsync(
        Guid userId,
        Guid paymentMethodId,
        CancellationToken cancellationToken = default);
}

public sealed class UserPaymentMethodService(
    IUnitOfWork unitOfWork,
    IDataProtectionProvider dataProtectionProvider) : IUserPaymentMethodService
{
    private const string ProtectedTokenPrefix = "hassa-dp:v1:";
    private readonly IDataProtector tokenProtector = dataProtectionProvider.CreateProtector(
        "Hassa_Backend.UserPaymentMethod.Token.v1");

    public async Task<IReadOnlyList<UserPaymentMethodDTO>> GetForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        return await unitOfWork.UserPaymentMethod
            .FindByCondition(m =>
                m.UserId == userId &&
                m.Status == UserPaymentMethodStatus.Active &&
                m.Token != "" &&
                (!m.TokenExpiresAt.HasValue || m.TokenExpiresAt > now),
                trackChanges: false)
            .OrderByDescending(m => m.IsDefault)
            .ThenByDescending(m => m.CreatedAt)
            .Select(m => new UserPaymentMethodDTO
            {
                Id = m.Id,
                PaymentType = m.PaymentType,
                Provider = m.Provider,
                LastFour = m.LastFour,
                CardBrand = m.CardBrand,
                IsDefault = m.IsDefault,
                TokenType = m.TokenType,
                TokenExpiresAt = m.TokenExpiresAt,
                CreatedAt = m.CreatedAt
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<UserPaymentMethodStatusDTO> GetStatusAsync(
        Guid userId,
        Guid paymentMethodId,
        CancellationToken cancellationToken = default)
    {
        var method = await unitOfWork.UserPaymentMethod
            .FindByCondition(m => m.Id == paymentMethodId && m.UserId == userId, trackChanges: false)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Payment method setup was not found.");

        var effectiveStatus = method.Status == UserPaymentMethodStatus.Active &&
                              method.TokenExpiresAt is { } expiresAt &&
                              expiresAt <= DateTime.UtcNow
            ? UserPaymentMethodStatus.Expired
            : method.Status;

        return new UserPaymentMethodStatusDTO
        {
            Id = method.Id,
            Provider = method.Provider,
            Status = effectiveStatus,
            FailureReason = method.FailureReason,
            PaymentMethod = effectiveStatus == UserPaymentMethodStatus.Active ? ToDto(method) : null
        };
    }

    public async Task SetDefaultAsync(Guid userId, Guid paymentMethodId, CancellationToken cancellationToken = default)
    {
        await unitOfWork.ExecuteInTransactionAsync(async _ =>
        {
            var now = DateTime.UtcNow;
            var methods = await unitOfWork.UserPaymentMethod
                .FindByCondition(m => m.UserId == userId, trackChanges: true)
                .ToListAsync(cancellationToken);

            var selected = methods.FirstOrDefault(m =>
                m.Id == paymentMethodId &&
                m.Status == UserPaymentMethodStatus.Active &&
                !string.IsNullOrWhiteSpace(m.Token) &&
                (!m.TokenExpiresAt.HasValue || m.TokenExpiresAt > now));

            if (selected is null)
                throw new InvalidOperationException("An active payment method was not found.");

            if (selected.IsDefault && methods.Count(m => m.IsDefault) == 1)
                return;

            foreach (var method in methods.Where(m => m.IsDefault))
            {
                method.IsDefault = false;
                method.UpdatedAt = now;
                unitOfWork.UserPaymentMethod.Update(method);
            }

            // The filtered unique index is immediate in PostgreSQL, so release the previous
            // default before assigning the new one while retaining transaction atomicity.
            await unitOfWork.SaveChangesAsync(cancellationToken);

            selected.IsDefault = true;
            selected.UpdatedAt = now;
            unitOfWork.UserPaymentMethod.Update(selected);
        }, cancellationToken);
    }

    public async Task DeleteAsync(Guid userId, Guid paymentMethodId, CancellationToken cancellationToken = default)
    {
        await unitOfWork.ExecuteInTransactionAsync(async _ =>
        {
            var methods = await unitOfWork.UserPaymentMethod
                .FindByCondition(m => m.UserId == userId, trackChanges: true)
                .ToListAsync(cancellationToken);

            var method = methods.FirstOrDefault(m => m.Id == paymentMethodId)
                ?? throw new InvalidOperationException("Payment method was not found.");

            var wasDefault = method.IsDefault;
            unitOfWork.UserPaymentMethod.Delete(method);

            // Release the unique active-default slot before promoting another method.
            await unitOfWork.SaveChangesAsync(cancellationToken);

            if (!wasDefault)
                return;

            var now = DateTime.UtcNow;
            var next = methods
                .Where(m => m.Id != method.Id &&
                            m.Status == UserPaymentMethodStatus.Active &&
                            !string.IsNullOrWhiteSpace(m.Token) &&
                            (!m.TokenExpiresAt.HasValue || m.TokenExpiresAt > now))
                .OrderByDescending(m => m.CreatedAt)
                .FirstOrDefault();

            if (next is null)
                return;

            next.IsDefault = true;
            next.UpdatedAt = now;
            unitOfWork.UserPaymentMethod.Update(next);
        }, cancellationToken);
    }

    public async Task<Guid> UpsertVerifiedTokenAsync(
        Guid userId,
        PaymentProvider provider,
        string? lastFour,
        string? cardBrand,
        string token,
        string? tokenType = null,
        DateTime? tokenExpiresAt = null,
        string? providerReference = null,
        Guid? pendingPaymentMethodId = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException("The provider completed setup without returning a reusable token.");

        var fingerprint = Fingerprint(token);
        UserPaymentMethod? method = null;

        if (pendingPaymentMethodId.HasValue)
        {
            method = await unitOfWork.UserPaymentMethod
                .FindByCondition(m =>
                    m.Id == pendingPaymentMethodId.Value &&
                    m.UserId == userId &&
                    m.Provider == provider,
                    trackChanges: true)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException("Payment method setup was not found.");
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(providerReference))
            {
                method = await unitOfWork.UserPaymentMethod
                    .FindByCondition(m =>
                        m.UserId == userId &&
                        m.Provider == provider &&
                        m.ProviderReference == providerReference,
                        trackChanges: true)
                    .FirstOrDefaultAsync(cancellationToken);
            }

            method ??= await unitOfWork.UserPaymentMethod
                    .FindByCondition(m =>
                        m.UserId == userId &&
                        m.Provider == provider &&
                        m.TokenFingerprint == fingerprint,
                        trackChanges: true)
                    .FirstOrDefaultAsync(cancellationToken);
        }

        var now = DateTime.UtcNow;
        if (method is null)
        {
            var hasActiveMethod = await unitOfWork.UserPaymentMethod
                .FindByCondition(m =>
                    m.UserId == userId &&
                    m.Status == UserPaymentMethodStatus.Active &&
                    m.Token != "",
                    trackChanges: false)
                .AnyAsync(cancellationToken);

            method = new UserPaymentMethod
            {
                Id = Guid.NewGuid(),
                CreatedAt = now,
                UserId = userId,
                PaymentType = PaymentType.CreditCard,
                Provider = provider,
                IsDefault = !hasActiveMethod
            };
            unitOfWork.UserPaymentMethod.Create(method);
        }

        if (pendingPaymentMethodId.HasValue)
        {
            var duplicate = await unitOfWork.UserPaymentMethod
                .FindByCondition(m =>
                    m.Id != method.Id &&
                    m.UserId == userId &&
                    m.Provider == provider &&
                    m.Status == UserPaymentMethodStatus.Active &&
                    m.TokenFingerprint == fingerprint,
                    trackChanges: true)
                .FirstOrDefaultAsync(cancellationToken);

            if (duplicate is null)
            {
                // Rows created before TokenFingerprint was introduced are backfilled lazily and
                // still participate in duplicate detection.
                var legacyCandidates = await unitOfWork.UserPaymentMethod
                    .FindByCondition(m =>
                        m.Id != method.Id &&
                        m.UserId == userId &&
                        m.Provider == provider &&
                        m.Status == UserPaymentMethodStatus.Active &&
                        m.TokenFingerprint == null,
                        trackChanges: true)
                    .ToListAsync(cancellationToken);

                duplicate = legacyCandidates.FirstOrDefault(candidate =>
                    TryUnprotect(candidate.Token, out var candidateToken) &&
                    Fingerprint(candidateToken) == fingerprint);
            }

            if (duplicate is not null)
            {
                method.IsDefault = duplicate.IsDefault;
                duplicate.IsDefault = false;
                unitOfWork.UserPaymentMethod.Update(duplicate);
                unitOfWork.UserPaymentMethod.Delete(duplicate);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }
        }

        method.Status = UserPaymentMethodStatus.Active;
        method.PaymentType = PaymentType.CreditCard;
        if (!string.IsNullOrWhiteSpace(lastFour))
            method.LastFour = lastFour;
        if (!string.IsNullOrWhiteSpace(cardBrand))
            method.CardBrand = cardBrand;
        method.Token = ProtectedTokenPrefix + tokenProtector.Protect(token);
        method.TokenFingerprint = fingerprint;
        method.TokenType = tokenType;
        method.TokenExpiresAt = NormalizeUtc(tokenExpiresAt);
        method.ProviderReference = providerReference;
        method.FailureReason = null;
        method.CreatedAt = NormalizeUtc(method.CreatedAt);
        method.DeletedAt = NormalizeUtc(method.DeletedAt);
        method.UpdatedAt = now;

        if (!method.IsDefault)
        {
            var hasOtherActiveMethod = await unitOfWork.UserPaymentMethod
                .FindByCondition(m =>
                    m.UserId == userId &&
                    m.Id != method.Id &&
                    m.Status == UserPaymentMethodStatus.Active &&
                    m.Token != "",
                    trackChanges: false)
                .AnyAsync(cancellationToken);
            method.IsDefault = !hasOtherActiveMethod;
        }

        return method.Id;
    }

    public async Task<DecryptedPaymentMethod> GetDecryptedTokenAsync(
        Guid userId,
        Guid paymentMethodId,
        CancellationToken cancellationToken = default)
    {
        var method = await unitOfWork.UserPaymentMethod
            .FindByCondition(m => m.Id == paymentMethodId && m.UserId == userId, trackChanges: false)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Payment method was not found.");

        if (method.Status != UserPaymentMethodStatus.Active)
            throw new InvalidOperationException("This payment method is not active.");

        if (string.IsNullOrWhiteSpace(method.Token))
            throw new InvalidOperationException("This payment method has no saved token to charge.");

        if (method.TokenExpiresAt is { } expiresAt && expiresAt <= DateTime.UtcNow)
            throw new InvalidOperationException("This payment method's saved token has expired.");

        if (!method.Token.StartsWith(ProtectedTokenPrefix, StringComparison.Ordinal))
            throw new InvalidOperationException("This payment method's saved token is unreadable.");

        try
        {
            var token = tokenProtector.Unprotect(method.Token[ProtectedTokenPrefix.Length..]);
            return new DecryptedPaymentMethod(token, method.Provider);
        }
        catch (CryptographicException)
        {
            throw new InvalidOperationException("This payment method's saved token is unreadable.");
        }
    }

    private static string Fingerprint(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static DateTime? NormalizeUtc(DateTime? value)
    {
        if (!value.HasValue)
            return null;

        return value.Value.Kind switch
        {
            DateTimeKind.Utc => value.Value,
            DateTimeKind.Local => value.Value.ToUniversalTime(),
            // Gateway timestamps without an offset represent UTC. Npgsql deliberately rejects
            // DateTimeKind.Unspecified for PostgreSQL "timestamp with time zone" columns.
            _ => DateTime.SpecifyKind(value.Value, DateTimeKind.Utc)
        };
    }

    private bool TryUnprotect(string protectedToken, out string token)
    {
        token = string.Empty;
        if (!protectedToken.StartsWith(ProtectedTokenPrefix, StringComparison.Ordinal))
            return false;

        try
        {
            token = tokenProtector.Unprotect(protectedToken[ProtectedTokenPrefix.Length..]);
            return true;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private static UserPaymentMethodDTO ToDto(UserPaymentMethod method) => new()
    {
        Id = method.Id,
        PaymentType = method.PaymentType,
        Provider = method.Provider,
        LastFour = method.LastFour,
        CardBrand = method.CardBrand,
        IsDefault = method.IsDefault,
        TokenType = method.TokenType,
        TokenExpiresAt = method.TokenExpiresAt,
        CreatedAt = method.CreatedAt
    };
}
