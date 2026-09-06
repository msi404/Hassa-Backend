using System.Diagnostics;
using System.Security.Claims;
using System.Text;
using Hassa_Backend.Models.DTOs.Logs;
using Hassa_Backend.Models.ActivityLogging;
using Hassa_Backend.Services.ActivityLogging;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace Hassa_Backend.Helpers;

/// <summary>
/// Captures one <see cref="UserActivityLog"/> per <b>authenticated</b> request and hands it to
/// <see cref="IUserActivityLogQueue"/>. It performs no I/O of its own: building and enqueuing the
/// record is in-memory and non-blocking, and any failure here is swallowed so it can never affect
/// the response. The <see cref="UserActivityLogPublisher"/> background worker ships the queue to
/// the external API.
/// </summary>
public sealed class UserActivityLogMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IUserActivityLogQueue _queue;
    private readonly IOptionsMonitor<UserActivityLogOptions> _options;
    private readonly ILogger<UserActivityLogMiddleware> _logger;

    public UserActivityLogMiddleware(
        RequestDelegate next,
        IUserActivityLogQueue queue,
        IOptionsMonitor<UserActivityLogOptions> options,
        ILogger<UserActivityLogMiddleware> logger)
    {
        _next = next;
        _queue = queue;
        _options = options;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var options = _options.CurrentValue;

        // Only authenticated requests, and only when the feature is on.
        if (!options.Enabled ||
            context.User?.Identity?.IsAuthenticated != true ||
            IsExcluded(context.Request.Path, options.ExcludedPathPrefixes))
        {
            await _next(context);
            return;
        }

        var capturedBody = await TryCaptureRequestBodyAsync(context, options);

        var startTimestamp = Stopwatch.GetTimestamp();
        var startedAt = DateTimeOffset.UtcNow;
        var threwStatusCode = 0;

        try
        {
            await _next(context);
        }
        catch
        {
            // UseExceptionHandler (registered earlier in the pipeline) will turn this into a 500;
            // record that rather than the not-yet-written status on the response.
            threwStatusCode = StatusCodes.Status500InternalServerError;
            throw;
        }
        finally
        {
            try
            {
                Enqueue(context, options, capturedBody, startedAt,
                    Stopwatch.GetElapsedTime(startTimestamp),
                    threwStatusCode != 0 ? threwStatusCode : context.Response.StatusCode);
            }
            catch (Exception ex)
            {
                // Logging must never break a request.
                _logger.LogError(ex, "Failed to capture user activity log.");
            }
        }
    }

    private void Enqueue(
        HttpContext context,
        UserActivityLogOptions options,
        string? capturedBody,
        DateTimeOffset startedAt,
        TimeSpan duration,
        int statusCode)
    {
        var user = context.User;
        _ = Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var userId);

        var log = new UserActivityLog
        {
            UserId = userId,
            // The access token carries no name claim today; the external system should
            // resolve the display name from UserId. Populated here only if a name claim exists.
            FullName = user.FindFirstValue(ClaimTypes.Name)
                       ?? user.FindFirstValue("name")
                       ?? user.Identity?.Name
                       ?? string.Empty,
            Method = context.Request.Method,
            Endpoint = BuildEndpoint(context),
            RequestBody = capturedBody,
            StatusCode = statusCode,
            DateTime = startedAt,
            DurationMilliseconds = (long)duration.TotalMilliseconds,
            IpAddress = context.Connection.RemoteIpAddress?.ToString(),
            UserAgent = context.Request.Headers.UserAgent.ToString() is { Length: > 0 } ua ? ua : null,
            TraceId = Activity.Current?.Id ?? context.TraceIdentifier
        };

        if (!_queue.TryEnqueue(log) && _queue.DroppedCount % 500 == 1)
        {
            _logger.LogWarning(
                "User activity log queue is full; {Dropped} records dropped so far. Raise UserActivityLog:QueueCapacity or check the publisher.",
                _queue.DroppedCount);
        }
    }

    /// <summary>
    /// The matched route template (e.g. "/api/products/{id}") rather than the literal URL, so
    /// ids stay aggregatable and query-string values - which can carry tokens or phone numbers -
    /// never reach the external sink. Falls back to the path (no query string) when no endpoint
    /// matched, e.g. a 404.
    /// </summary>
    private static string BuildEndpoint(HttpContext context)
    {
        if (context.GetEndpoint() is RouteEndpoint routeEndpoint &&
            routeEndpoint.RoutePattern.RawText is { Length: > 0 } template)
        {
            return "/" + template.TrimStart('/');
        }

        return context.Request.Path.HasValue ? context.Request.Path.Value! : "/";
    }

    private static bool IsExcluded(PathString path, string[] prefixes)
    {
        foreach (var prefix in prefixes)
        {
            if (path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static async Task<string?> TryCaptureRequestBodyAsync(HttpContext context, UserActivityLogOptions options)
    {
        if (!options.CaptureRequestBody ||
            options.MaxRequestBodyBytes <= 0 ||
            context.Request.ContentLength is null or 0 ||
            IsExcluded(context.Request.Path, options.BodyRedactedPathPrefixes))
            return null;

        try
        {
            context.Request.EnableBuffering();

            var limit = options.MaxRequestBodyBytes;
            var buffer = new byte[limit];
            var total = 0;
            int read;
            while (total < limit &&
                   (read = await context.Request.Body.ReadAsync(buffer.AsMemory(total, limit - total))) > 0)
            {
                total += read;
            }

            context.Request.Body.Position = 0;

            if (total == 0)
                return null;

            var text = Encoding.UTF8.GetString(buffer, 0, total);
            return context.Request.ContentLength > limit ? text + "…[truncated]" : text;
        }
        catch
        {
            // Reset position best-effort and give up on the body.
            try { context.Request.Body.Position = 0; } catch { /* ignore */ }
            return null;
        }
    }
}

public static class UserActivityLogMiddlewareExtensions
{
    /// <summary>
    /// Registers <see cref="UserActivityLogMiddleware"/>. Call this AFTER UseAuthentication so
    /// <c>context.User</c> is populated - the middleware ignores unauthenticated requests.
    /// </summary>
    public static IApplicationBuilder UseUserActivityLogging(this IApplicationBuilder app) =>
        app.UseMiddleware<UserActivityLogMiddleware>();
}
