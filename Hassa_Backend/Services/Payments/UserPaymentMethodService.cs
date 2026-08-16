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
    Task SetDefaultAsync(Guid userId, Guid paymentMethodId, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid userId, Guid paymentMethodId, CancellationToken cancellationToken = default);

    /// Records (or refreshes) the card used for a successful payment so it can be shown as a
    /// saved method later, and - when the gateway reported one - stores an encrypted token/binding
    /// that can be charged directly later. Does not persist on its own - callers apply it as part
    /// of their own unit of work/transaction.
    Task UpsertFromPaymentAsync(
        Guid userId,
        PaymentProvider provider,
        string? lastFour,
        string? cardBrand,
        string? token = null,
        string? tokenType = null,
        DateTime? tokenExpiresAt = null,
        string? providerReference = null,
        CancellationToken cancellationToken = default);

    /// Decrypts the stored token/binding for a saved method so it can be charged directly.
    /// Throws InvalidOperationException if the method isn't found, doesn't belong to the caller,
    /// has no usable token, or the token has expired.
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
        => await unitOfWork.UserPaymentMethod
            .FindByCondition(m => m.UserId == userId, trackChanges: false)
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
                CreatedAt = m.CreatedAt
            })
            .ToListAsync(cancellationToken);

    public async Task SetDefaultAsync(Guid userId, Guid paymentMethodId, CancellationToken cancellationToken = default)
    {
        var methods = await unitOfWork.UserPaymentMethod
            .FindByCondition(m => m.UserId == userId, trackChanges: true)
            .ToListAsync(cancellationToken);

        if (methods.All(m => m.Id != paymentMethodId))
            throw new InvalidOperationException("Payment method was not found.");

        foreach (var method in methods)
        {
            var shouldBeDefault = method.Id == paymentMethodId;
            if (method.IsDefault == shouldBeDefault)
                continue;

            method.IsDefault = shouldBeDefault;
            method.UpdatedAt = DateTime.UtcNow;
            unitOfWork.UserPaymentMethod.Update(method);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid userId, Guid paymentMethodId, CancellationToken cancellationToken = default)
    {
        var method = await unitOfWork.UserPaymentMethod
            .FindByCondition(m => m.Id == paymentMethodId && m.UserId == userId, trackChanges: true)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Payment method was not found.");

        var wasDefault = method.IsDefault;
        unitOfWork.UserPaymentMethod.Delete(method);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (!wasDefault)
            return;

        // Promote the most recently used remaining method so the user always has a default.
        var next = await unitOfWork.UserPaymentMethod
            .FindByCondition(m => m.UserId == userId, trackChanges: true)
            .OrderByDescending(m => m.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (next is null)
            return;

        next.IsDefault = true;
        next.UpdatedAt = DateTime.UtcNow;
        unitOfWork.UserPaymentMethod.Update(next);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task UpsertFromPaymentAsync(
        Guid userId,
        PaymentProvider provider,
        string? lastFour,
        string? cardBrand,
        string? token = null,
        string? tokenType = null,
        DateTime? tokenExpiresAt = null,
        string? providerReference = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(lastFour) && string.IsNullOrWhiteSpace(token))
            return;

        var protectedToken = string.IsNullOrWhiteSpace(token)
            ? null
            : ProtectedTokenPrefix + tokenProtector.Protect(token);

        var existing = string.IsNullOrWhiteSpace(lastFour)
            ? null
            : await unitOfWork.UserPaymentMethod
                .FindByCondition(m => m.UserId == userId && m.Provider == provider && m.LastFour == lastFour, trackChanges: true)
                .FirstOrDefaultAsync(cancellationToken);

        if (existing is not null)
        {
            if (!string.IsNullOrWhiteSpace(cardBrand))
                existing.CardBrand = cardBrand;
            if (protectedToken is not null)
            {
                existing.Token = protectedToken;
                existing.TokenType = tokenType;
                existing.TokenExpiresAt = tokenExpiresAt;
                existing.ProviderReference = providerReference;
            }
            existing.UpdatedAt = DateTime.UtcNow;
            unitOfWork.UserPaymentMethod.Update(existing);
            return;
        }

        var hasAny = await unitOfWork.UserPaymentMethod
            .FindByCondition(m => m.UserId == userId, trackChanges: false)
            .AnyAsync(cancellationToken);

        unitOfWork.UserPaymentMethod.Create(new UserPaymentMethod
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            UserId = userId,
            PaymentType = PaymentType.CreditCard,
            Provider = provider,
            LastFour = lastFour,
            CardBrand = cardBrand,
            Token = protectedToken ?? string.Empty,
            TokenType = tokenType,
            TokenExpiresAt = tokenExpiresAt,
            ProviderReference = providerReference,
            IsDefault = !hasAny
        });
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

        if (string.IsNullOrWhiteSpace(method.Token))
            throw new InvalidOperationException("This payment method has no saved token to charge.");

        if (method.TokenExpiresAt is { } expiresAt && expiresAt <= DateTime.UtcNow)
            throw new InvalidOperationException("This payment method's saved token has expired.");

        if (!method.Token.StartsWith(ProtectedTokenPrefix, StringComparison.Ordinal))
            throw new InvalidOperationException("This payment method's saved token is unreadable.");

        var token = tokenProtector.Unprotect(method.Token[ProtectedTokenPrefix.Length..]);
        return new DecryptedPaymentMethod(token, method.Provider);
    }
}
