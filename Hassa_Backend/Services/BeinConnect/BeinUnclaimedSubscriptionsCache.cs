using System.Collections.Concurrent;
using System.Text.Json;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.DTOs.Core;
using Microsoft.EntityFrameworkCore;

namespace Hassa_Backend.Services.BeinConnect;

public interface IBeinUnclaimedSubscriptionsCache
{
    Task<string> GetJsonAsync(Guid userId, CancellationToken cancellationToken);
}

/// <summary>
/// Backs the SSE unclaimed-subscriptions stream. Registered as a singleton so every open
/// connection shares it: with N concurrent connections for the same user (multiple tabs/devices,
/// or just many users polling on their own interval), only one DB query runs per user per
/// <see cref="Ttl"/> window - everyone else reads the cached JSON straight from memory. A
/// per-user <see cref="SemaphoreSlim"/> collapses concurrent cache misses into a single query
/// (no stampede) instead of letting every waiting connection re-run it.
/// </summary>
public sealed class BeinUnclaimedSubscriptionsCache(IServiceScopeFactory scopeFactory)
    : IBeinUnclaimedSubscriptionsCache
{
    // How stale a client's view can get. Short enough that nobody notices, long enough to
    // actually absorb bursts of concurrent SSE connections instead of one query each.
    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(5);

    private static readonly JsonSerializerOptions PayloadJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly ConcurrentDictionary<Guid, Entry> _entries = new();
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _locks = new();

    public async Task<string> GetJsonAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (TryGetFresh(userId, out var fresh))
            return fresh;

        var gate = _locks.GetOrAdd(userId, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            // Another connection for this user may have refreshed it while we waited on the gate.
            if (TryGetFresh(userId, out fresh))
                return fresh;

            var json = await FetchAsync(userId, cancellationToken);
            _entries[userId] = new Entry(json, DateTime.UtcNow);
            return json;
        }
        finally
        {
            gate.Release();
        }
    }

    private bool TryGetFresh(Guid userId, out string json)
    {
        if (_entries.TryGetValue(userId, out var entry) && DateTime.UtcNow - entry.FetchedAtUtc < Ttl)
        {
            json = entry.Json;
            return true;
        }

        json = string.Empty;
        return false;
    }

    private async Task<string> FetchAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var subscriptions = await unitOfWork.BeinConnectSubscription
            .FindByCondition(
                subscription => subscription.UserId == userId && !subscription.IsClaimed,
                trackChanges: false)
            .OrderByDescending(subscription => subscription.CreatedAt)
            .ThenBy(subscription => subscription.Id)
            .Select(subscription => new BeinConnectSubscriptionDTO
            {
                Id = subscription.Id,
                CreatedAt = subscription.CreatedAt,
                UpdatedAt = subscription.UpdatedAt,
                OrderItemId = subscription.OrderItemId,
                OrderItemName = subscription.OrderItem.Name,
                UserId = subscription.UserId,
                ProvinceId = subscription.ProvinceId,
                IsClaimed = subscription.IsClaimed,
                ClientName = subscription.User.FullName,
                PhoneNumber = subscription.PhoneNumber,
                FirstName = subscription.FirstName,
                LastName = subscription.LastName
            })
            .ToListAsync(cancellationToken);

        return JsonSerializer.Serialize(subscriptions, PayloadJsonOptions);
    }

    private sealed record Entry(string Json, DateTime FetchedAtUtc);
}
