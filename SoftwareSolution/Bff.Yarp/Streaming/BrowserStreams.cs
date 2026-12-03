using System.Collections.Concurrent;
using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace Bff.Yarp.Streaming;

/// <summary>The open event streams, one per browser tab.</summary>
/// <remarks>
/// Nothing here is kept or replayed. A stream's first event is "subscribed", which means
/// "you're live now, and whatever you missed isn't coming: look again". Every other rule
/// follows from that: losing a stream is fine, and silently losing an event isn't.
///
/// FOR REAL: this is one process's streams. With two BFFs, each answer from NATS reaches one
/// of them, and the person's tab may be on the other. Events would have to go to every
/// instance (a plain NATS subject would do: nothing needs storing).
/// </remarks>
public sealed class BrowserStreams(IHostApplicationLifetime lifetime)
{
    // A tab this far behind has stopped reading (frozen, or asleep).
    private const int Capacity = 64;

    // Proxies commonly close a connection that's been idle for 30 to 60 seconds.
    private static readonly TimeSpan Heartbeat = TimeSpan.FromSeconds(20);

    // WHY a channel each: a channel's readers compete, so two tabs sharing one would each get
    // half of the events.
    private readonly ConcurrentDictionary<Guid, (Guid UserId, Channel<SseItem<object>> Channel)> _open = new();

    /// <param name="signedInUntil">
    /// When the cookie it was opened with expires. If that's been renewed since, the browser reconnects with the new one.
    /// </param>
    public async IAsyncEnumerable<SseItem<object>> Open(Guid userId, DateTimeOffset? signedInUntil,
        [EnumeratorCancellation] CancellationToken cancellation)
    {
        var channel = Channel.CreateBounded<SseItem<object>>(Capacity);
        var id = Guid.NewGuid();
        // Listening before saying so: nothing can fall between "look again" and the next event.
        _open[id] = (userId, channel);
        await using var heartbeat = new Timer(
            _ => Offer(channel, new SseItem<object>(new { }, "heartbeat")), null, Heartbeat, Heartbeat);
        await using var expiry = new Timer(_ => channel.Writer.TryComplete(), null, Until(signedInUntil), Timeout.InfiniteTimeSpan);
        // An open stream is a request in flight, and shutting down would wait for it.
        await using var stopping = lifetime.ApplicationStopping.Register(() => channel.Writer.TryComplete());

        try
        {
            yield return new SseItem<object>(new { }, "subscribed");
            await foreach (var item in channel.Reader.ReadAllAsync(cancellation)) yield return item;
        }
        finally
        {
            _open.TryRemove(id, out _);
        }
    }

    public void Send(BrowserEvent sent)
    {
        var item = new SseItem<object>(sent.Data, sent.Type);
        foreach (var (userId, channel) in _open.Values)
            if (sent.To is null || sent.To == userId) Offer(channel, item);
    }

    /// <summary>Ends all of someone's streams, because they signed out in one of their tabs.</summary>
    /// <remarks>
    /// Every tab reconnects by itself, a few seconds later. In the browser they signed out of, that's a 401, and the
    /// page finds out. If they're signed in on another machine too, it carries on.
    /// </remarks>
    public void End(Guid userId)
    {
        foreach (var (owner, channel) in _open.Values)
            if (owner == userId) channel.Writer.TryComplete();
    }

    private static TimeSpan Until(DateTimeOffset? time)
    {
        if (time is null) return Timeout.InfiniteTimeSpan;
        var left = time.Value - DateTimeOffset.UtcNow;
        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }

    // Full: end the stream rather than drop the event. The browser reconnects and looks again.
    private static void Offer(Channel<SseItem<object>> channel, SseItem<object> item)
    {
        if (!channel.Writer.TryWrite(item)) channel.Writer.TryComplete();
    }
}
