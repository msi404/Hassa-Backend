using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading.Channels;
using Hassa_Backend.Data;
using Hassa_Backend.Models.DTOs.Logs;
using Hassa_Backend.Models.ActivityLogging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Hassa_Backend.Services.ActivityLogging;

/// <summary>
/// Drains <see cref="IUserActivityLogQueue"/> in batches, resolves the user's display name,
/// and POSTs each batch to the external API. This is the only activity-logging component that
/// touches the network or the database, keeping both off the request path. Retry / back-off /
/// circuit-breaking is handled by the standard resilience handler on the named
/// <see cref="HttpClient"/>; a batch that still fails is dropped (activity logs are best-effort).
/// </summary>
public sealed class UserActivityLogPublisher : BackgroundService
{
    public const string HttpClientName = "UserActivityLogPublisher";

    private static readonly TimeSpan NameCacheTtl = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan ShutdownDrainTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan LoopErrorBackoff = TimeSpan.FromSeconds(2);

    private readonly IUserActivityLogQueue _queue;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IMemoryCache _nameCache;
    private readonly ILogger<UserActivityLogPublisher> _logger;
    private readonly UserActivityLogOptions _options;

    private readonly int _batchSize;
    private readonly TimeSpan _flushInterval;

    public UserActivityLogPublisher(
        IUserActivityLogQueue queue,
        IHttpClientFactory httpClientFactory,
        IServiceScopeFactory scopeFactory,
        IMemoryCache nameCache,
        IOptions<UserActivityLogOptions> options,
        ILogger<UserActivityLogPublisher> logger)
    {
        _queue = queue;
        _httpClientFactory = httpClientFactory;
        _scopeFactory = scopeFactory;
        _nameCache = nameCache;
        _logger = logger;
        _options = options.Value;

        _batchSize = Math.Clamp(_options.BatchSize, 1, 1000);
        _flushInterval = TimeSpan.FromSeconds(Math.Clamp(_options.FlushIntervalSeconds, 1, 120));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
            return;

        _logger.LogInformation(
            "User activity log publisher started. Target {Url}, batch {BatchSize}, flush every {Flush}s.",
            _options.ExternalApiUrl, _batchSize, _flushInterval.TotalSeconds);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    var processed = await PumpBatchAsync(stoppingToken);
                    if (processed == 0)
                        break; // channel completed - only happens on shutdown
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    // A bug or transient fault must not crash the host (BackgroundService
                    // default is StopHost). Log, pause briefly, keep draining.
                    _logger.LogError(ex, "User activity log publisher loop iteration failed; continuing.");
                    await Task.Delay(LoopErrorBackoff, stoppingToken).ConfigureAwait(false);
                }
            }
        }
        finally
        {
            await DrainRemainingAsync();
        }
    }

    /// <summary>
    /// Accumulates one batch (up to <see cref="_batchSize"/>, or whatever is pending, or until the
    /// flush interval elapses) and ships it. Returns the number of records processed; 0 means the
    /// channel has been completed.
    /// </summary>
    private async Task<int> PumpBatchAsync(CancellationToken cancellationToken)
    {
        var reader = _queue.Reader;

        if (!await reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false))
            return 0;

        var batch = new List<UserActivityLog>(_batchSize);

        using var linger = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linger.CancelAfter(_flushInterval);

        try
        {
            while (batch.Count < _batchSize)
            {
                if (reader.TryRead(out var item))
                {
                    batch.Add(item);
                    continue;
                }

                // Nothing pending right now - send what we have instead of waiting out the linger.
                if (reader.CanCount && reader.Count == 0)
                    break;

                if (!await reader.WaitToReadAsync(linger.Token).ConfigureAwait(false))
                    break;
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // flush interval elapsed
        }

        if (batch.Count == 0)
            return 0;

        await EnrichWithUserNamesAsync(batch, cancellationToken).ConfigureAwait(false);
        await SendBatchAsync(batch, cancellationToken).ConfigureAwait(false);
        return batch.Count;
    }

    private async Task DrainRemainingAsync()
    {
        var reader = _queue.Reader;
        if (reader.CanCount && reader.Count == 0)
            return;

        using var timeout = new CancellationTokenSource(ShutdownDrainTimeout);
        var batch = new List<UserActivityLog>(_batchSize);

        try
        {
            while (!timeout.IsCancellationRequested && reader.TryRead(out var item))
            {
                batch.Add(item);
                if (batch.Count < _batchSize)
                    continue;

                await EnrichWithUserNamesAsync(batch, timeout.Token).ConfigureAwait(false);
                await SendBatchAsync(batch, timeout.Token).ConfigureAwait(false);
                batch = new List<UserActivityLog>(_batchSize);
            }

            if (batch.Count > 0)
            {
                await EnrichWithUserNamesAsync(batch, timeout.Token).ConfigureAwait(false);
                await SendBatchAsync(batch, timeout.Token).ConfigureAwait(false);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not fully drain pending activity logs on shutdown ({Count} left in the last batch).", batch.Count);
        }
    }

    /// <summary>
    /// The access token carries no name claim, so records arrive with an empty <see cref="UserActivityLog.FullName"/>.
    /// Resolve it here (off the request path): distinct ids per batch, memory-cached, one DB round trip for the misses.
    /// </summary>
    private async Task EnrichWithUserNamesAsync(IReadOnlyList<UserActivityLog> batch, CancellationToken cancellationToken)
    {
        var unresolved = batch
            .Where(record => string.IsNullOrEmpty(record.FullName) && record.UserId != Guid.Empty)
            .Select(record => record.UserId)
            .Distinct()
            .ToList();

        if (unresolved.Count == 0)
            return;

        var names = new Dictionary<Guid, string>(unresolved.Count);
        var toQuery = new List<Guid>();

        foreach (var userId in unresolved)
        {
            if (_nameCache.TryGetValue(CacheKey(userId), out string? cached) && cached is not null)
                names[userId] = cached;
            else
                toQuery.Add(userId);
        }

        if (toQuery.Count > 0)
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<AppData>();

                var rows = await db.Users
                    .AsNoTracking()
                    .Where(user => toQuery.Contains(user.Id))
                    .Select(user => new { user.Id, user.FullName })
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false);

                foreach (var row in rows)
                {
                    var name = row.FullName ?? string.Empty;
                    names[row.Id] = name;
                    _nameCache.Set(CacheKey(row.Id), name, NameCacheTtl);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not resolve user names for an activity-log batch; sending without them.");
            }
        }

        foreach (var record in batch)
        {
            if (string.IsNullOrEmpty(record.FullName) && names.TryGetValue(record.UserId, out var resolved))
                record.FullName = resolved;
        }
    }

    private async Task SendBatchAsync(IReadOnlyList<UserActivityLog> batch, CancellationToken cancellationToken)
    {
        var client = _httpClientFactory.CreateClient(HttpClientName);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, _options.ExternalApiUrl)
            {
                Content = JsonContent.Create(batch)
            };
            ApplyApiKey(request);

            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
                return;

            _logger.LogError(
                "External activity-log API returned {Status}; dropping a batch of {Count} records.",
                (int)response.StatusCode, batch.Count);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex, "Failed to deliver a batch of {Count} activity-log records after resilience retries; dropping it.",
                batch.Count);
        }
    }

    private void ApplyApiKey(HttpRequestMessage request)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            return;

        if (string.Equals(_options.ApiKeyHeader, "Authorization", StringComparison.OrdinalIgnoreCase) && _options.ApiKeyIsBearer)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
        else
            request.Headers.TryAddWithoutValidation(_options.ApiKeyHeader, _options.ApiKey);
    }

    private static string CacheKey(Guid userId) => $"useractivity:name:{userId}";
}
