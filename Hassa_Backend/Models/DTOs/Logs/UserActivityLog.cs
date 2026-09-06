namespace Hassa_Backend.Models.DTOs.Logs;

public class UserActivityLog
{
    public Guid UserId { get; set; } 

    public required string FullName { get; set; }

    public required string Method { get; set; }

    public required string Endpoint { get; set; }

    public string? RequestBody { get; set; }

    public int StatusCode { get; set; }

    public DateTimeOffset DateTime { get; set; }

    public long DurationMilliseconds { get; set; }

    public string? IpAddress { get; set; }

    public string? UserAgent { get; set; }

    public string? TraceId { get; set; }
}