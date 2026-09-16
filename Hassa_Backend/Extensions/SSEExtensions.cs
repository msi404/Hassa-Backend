using Hassa_Backend.Helpers;
using Hassa_Backend.Services.BeinConnect;
using Microsoft.AspNetCore.Http.Features;

namespace Hassa_Backend.Extensions
{
    /// <summary>
    /// Server-Sent Events endpoints. This is minimal-API, not MVC, so the global auth fallback
    /// policy (<c>RequireAuthenticatedUser</c>, see <c>AddAuthConfig</c>) is what blocks anonymous
    /// callers here - there's no controller pipeline for <c>DynamicAuthActionFilter</c> to attach
    /// to. That's fine: like <see cref="Controllers.BeinController"/>, this only ever returns the
    /// caller's own rows, scoped by the JWT's user id, so there's no role/permission matrix to check.
    /// </summary>
    public static class SSEExtensions
    {
        // Cheap: just a dictionary read on <see cref="IBeinUnclaimedSubscriptionsCache"/> most of
        // the time, not a DB round trip - see that type for the actual query cadence (its Ttl).
        // Checking often here is what makes the stream feel live despite that shared cache.
        private const int PollIntervalMs = 5_000;
        private static readonly TimeSpan MaxStreamDuration = TimeSpan.FromMinutes(15);

        /// <summary>
        /// Streams the signed-in user's unclaimed BeIN Connect subscriptions
        /// (<c>IsClaimed == false</c>) so a client left open (e.g. mid activation-form) sees the
        /// row drop off once it's claimed, without polling the REST endpoint itself.
        /// </summary>
        public static IEndpointRouteBuilder MapSSE(this IEndpointRouteBuilder endpoints)
        {
            endpoints.MapGet("api/v1/bein/premium-stream", async (
                HttpContext context, IBeinUnclaimedSubscriptionsCache cache) =>
            {
                var userId = CurrentUser.GetUserId();
                if (userId is null)
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return;
                }

                // Bounded so an abandoned client can't pin a connection (and its poll loop) open forever.
                using var maxDurationCts = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
                maxDurationCts.CancelAfter(MaxStreamDuration);

                await WriteSseAsync(
                    context,
                    token => cache.GetJsonAsync(userId.Value, token),
                    PollIntervalMs,
                    maxDurationCts.Token);
            })
            .RequireAuthorization()
            .WithName("BeinPremiumUnclaimedSubscriptionsStream");

            return endpoints;
        }

        private static async Task WriteSseAsync(
            HttpContext context,
            Func<CancellationToken, Task<string>> dataProvider,
            int intervalMs,
            CancellationToken token)
        {
            var response = context.Response;

            response.StatusCode = StatusCodes.Status200OK;

            // Never let a proxy or the browser cache someone's phone number / subscription state.
            response.Headers.ContentType = "text/event-stream; charset=utf-8";
            response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
            response.Headers.Pragma = "no-cache";
            response.Headers.Expires = "0";
            response.Headers.Connection = "keep-alive";
            // The app runs behind an Nginx TLS-terminating reverse proxy, which buffers upstream
            // responses by default - that would hold every event until the connection closes.
            response.Headers["X-Accel-Buffering"] = "no";

            context.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();

            string? lastPayload = null;

            try
            {
                while (!token.IsCancellationRequested)
                {
                    var json = await dataProvider(token);

                    // Only emit a real message when the data changed; otherwise send a comment
                    // frame so the connection (and any intermediary) stays alive without firing
                    // the client's onmessage handler on every poll.
                    if (json != lastPayload)
                    {
                        await response.WriteAsync("event: unclaimed-subscriptions\n", token);
                        await response.WriteAsync("data: ", token);
                        await response.WriteAsync(json, token);
                        await response.WriteAsync("\n\n", token);
                        lastPayload = json;
                    }
                    else
                    {
                        await response.WriteAsync(": keep-alive\n\n", token);
                    }

                    await response.Body.FlushAsync(token);
                    await Task.Delay(intervalMs, token);
                }
            }
            catch (OperationCanceledException)
            {
                // Client disconnected, or the max-duration cap tripped - stop writing.
                // EventSource clients reconnect on their own.
            }
        }
    }
}
