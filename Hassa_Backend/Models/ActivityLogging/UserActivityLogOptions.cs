namespace Hassa_Backend.Models.ActivityLogging;

/// <summary>
/// Bound from the "UserActivityLog" configuration section. Controls the middleware that
/// captures one <see cref="Hassa_Backend.Models.DTOs.Logs.UserActivityLog"/> per authenticated
/// request, buffers it in an in-memory queue, and ships it to an external API from a
/// background worker so the request thread never waits on the network.
/// </summary>
public sealed class UserActivityLogOptions
{
    public const string SectionName = "UserActivityLog";

    /// <summary>
    /// Master switch. The publisher is registered at start-up only when this is true, so
    /// turning the feature <b>on</b> needs an application restart; the middleware reads it live,
    /// so turning it <b>off</b> takes effect immediately.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>Absolute URL that receives a JSON array of activity-log records via POST.</summary>
    public string ExternalApiUrl { get; set; } = "";

    /// <summary>Optional bearer/api key sent to the external API.</summary>
    public string? ApiKey { get; set; }

    /// <summary>Header the <see cref="ApiKey"/> is sent in. Default "Authorization" as a bearer token.</summary>
    public string ApiKeyHeader { get; set; } = "Authorization";

    /// <summary>Prefix "Bearer " when the key goes in the Authorization header.</summary>
    public bool ApiKeyIsBearer { get; set; } = true;

    /// <summary>Max records held in memory. A full queue drops new records rather than blocking the request.</summary>
    public int QueueCapacity { get; set; } = 10_000;

    /// <summary>Max records sent to the external API in one POST.</summary>
    public int BatchSize { get; set; } = 50;

    /// <summary>How often the worker flushes a partial batch.</summary>
    public int FlushIntervalSeconds { get; set; } = 5;

    /// <summary>HTTP timeout for a single POST to the external API.</summary>
    public int HttpTimeoutSeconds { get; set; } = 10;

    /// <summary>Retries for a failed batch before it is dropped.</summary>
    public int MaxSendRetries { get; set; } = 2;

    /// <summary>
    /// Capture the request body onto the record. OFF by default: request bodies contain
    /// passwords, OTPs and payment details, and this ships them to a third party.
    /// </summary>
    public bool CaptureRequestBody { get; set; }

    /// <summary>Request body is truncated to this many bytes when <see cref="CaptureRequestBody"/> is on.</summary>
    public int MaxRequestBodyBytes { get; set; } = 4096;

    /// <summary>Request path prefixes that are never logged (auth, docs, static, health, ...). Case-insensitive.</summary>
    public string[] ExcludedPathPrefixes { get; set; } =
    {
        "/api/auth",
        "/api/customerauth",
        "/api/payments",
        "/api/checkout",
        "/scalar",
        "/openapi",
        "/swagger",
        "/health",
        "/uploads",
        "/images"
    };

    /// <summary>
    /// Even when <see cref="CaptureRequestBody"/> is on, bodies for these path prefixes are never
    /// captured (belt-and-braces for anything sensitive that slips past <see cref="ExcludedPathPrefixes"/>).
    /// </summary>
    public string[] BodyRedactedPathPrefixes { get; set; } =
    {
        "/api/auth",
        "/api/customerauth",
        "/api/payments",
        "/api/checkout",
        "/api/profile"
    };
}
