using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.UserManagment;
using Hassa_Backend.Models.Entities.UserManagment;
using Hassa_Backend.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services.Payments;

public interface IUserPaymentMethodService
{
    Task<IReadOnlyList<UserPaymentMethodDTO>> GetForUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task SetDefaultAsync(Guid userId, Guid paymentMethodId, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid userId, Guid paymentMethodId, CancellationToken cancellationToken = default);

    /// Records (or refreshes) the card used for a successful payment so it can be shown as a
    /// saved method later. Metadata-only: does not enable charging without a redirect. Does not
    /// persist on its own - callers apply it as part of their own unit of work/transaction.
    Task UpsertFromPaymentAsync(
        Guid userId,
        PaymentProvider provider,
        string? lastFour,
        string? cardBrand,
        CancellationToken cancellationToken = default);
}

public sealed class UserPaymentMethodService(IUnitOfWork unitOfWork) : IUserPaymentMethodService
{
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
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(lastFour))
            return;

        var existing = await unitOfWork.UserPaymentMethod
            .FindByCondition(m => m.UserId == userId && m.Provider == provider && m.LastFour == lastFour, trackChanges: true)
            .FirstOrDefaultAsync(cancellationToken);

        if (existing is not null)
        {
            if (!string.IsNullOrWhiteSpace(cardBrand))
                existing.CardBrand = cardBrand;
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
            IsDefault = !hasAny
        });
    }
}
