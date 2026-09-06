using System.Threading.Channels;
using Hassa_Backend.Models.DTOs.Logs;
using Hassa_Backend.Models.ActivityLogging;
using Microsoft.Extensions.Options;

namespace Hassa_Backend.Services.ActivityLogging;

/// <summary>
/// In-memory hand-off between the request pipeline (producer) and the background publisher
/// (consumer). Backed by a bounded <see cref="Channel{T}"/>: when it is full, the newest
/// record is dropped instead of blocking the request thread - activity logging must never
/// add latency to or fail a user request.
/// </summary>
public interface IUserActivityLogQueue
{
    /// <summary>Non-blocking. Returns false if the record was dropped because the queue is full.</summary>
    bool TryEnqueue(UserActivityLog log);

    ChannelReader<UserActivityLog> Reader { get; } 

    /// <summary>Total records dropped since start-up because the queue was full.</summary>
    long DroppedCount { get; }
}

public sealed class UserActivityLogQueue : IUserActivityLogQueue
{
    private readonly Channel<UserActivityLog> _channel;
    private long _dropped;

    public UserActivityLogQueue(IOptions<UserActivityLogOptions> options)
    {
        var capacity = Math.Max(128, options.Value.QueueCapacity);

        _channel = Channel.CreateBounded<UserActivityLog>(new BoundedChannelOptions(capacity)
        {
            // The producer only ever calls TryWrite, which never blocks. "Wait" mode (rather
            // than DropWrite) is chosen so a full queue makes TryWrite return false, letting us
            // count the drop instead of discarding it silently.
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false,
            AllowSynchronousContinuations = false
        });
    }

    public ChannelReader<UserActivityLog> Reader => _channel.Reader;

    public long DroppedCount => Interlocked.Read(ref _dropped);

    public bool TryEnqueue(UserActivityLog log)
    {
        if (_channel.Writer.TryWrite(log))
            return true;

        Interlocked.Increment(ref _dropped);
        return false;
    }
}
