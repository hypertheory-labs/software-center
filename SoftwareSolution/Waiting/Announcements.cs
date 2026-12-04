using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;

namespace Waiting;

/// <summary>Reads what the catalog has told everyone, from the first item ever, and then keeps up.</summary>
/// <remarks>
/// WHY it's kept in memory, and all read again at the start: there isn't much, and a database would be one more thing to look after.
/// WHY it asks for the subject and the time, and never opens a message: they're all it needs, so it needs none of our types.
/// </remarks>
public class Announcements(IConfiguration configuration, TimeProvider time, ILogger<Announcements> log) : BackgroundService
{
    private static readonly TimeSpan TooLong = TimeSpan.FromSeconds(4);

    private (Waits Waits, DateTimeOffset At)? _latest;

    /// <summary>Null if we can't hear.</summary>
    /// <remarks>WHY null, and not what we knew last: "nobody's waiting" and "I can't hear" look the same, unless somebody makes sure they don't.</remarks>
    public Waits? Waits => _latest is { } latest && time.GetUtcNow() - latest.At < TooLong ? latest.Waits : null;

    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        await using var nats = new NatsConnection(new NatsOpts { Url = configuration.GetConnectionString("nats")! });
        var (waits, next) = (new Waits(), 1UL);

        while (!stopping.IsCancellationRequested)
        {
            try
            {
                (waits, next) = await ReadOn(new NatsJSContext(nats), waits, next, stopping);
                _latest = (waits, time.GetUtcNow());
            }
            catch (NatsException e) // and try again. Uncaught, it would stop the whole app
            {
                log.LogWarning("We can't hear the catalog: {Why}", e.Message);
            }

            await Task.Delay(TimeSpan.FromSeconds(1), stopping);
        }
    }

    /// <summary>Everything from there to the end, and where the end was.</summary>
    private static async Task<(Waits, ulong)> ReadOn(NatsJSContext jetStream, Waits waits, ulong next, CancellationToken stopping)
    {
        var end = (await jetStream.GetStreamAsync("CATALOG", cancellationToken: stopping)).Info.State.LastSeq;
        if (end + 1 < next) (waits, next) = (new Waits(), 1); // it's a new stream, so what we knew is about another one
        if (end + 1 == next) return (waits, next);

        var consumer = await jetStream.CreateOrderedConsumerAsync("CATALOG", new NatsJSOrderedConsumerOpts
        {
            FilterSubjects = ["catalog.evt.>"],
            DeliverPolicy = ConsumerConfigDeliverPolicy.ByStartSequence,
            OptStartSeq = next,
        }, stopping);

        for (var more = true; more;)
        {
            more = false;
            await foreach (var message in consumer.FetchNoWaitAsync<byte[]>(new NatsJSFetchOpts { MaxMsgs = 1000 }, cancellationToken: stopping))
            {
                more = true;
                // catalog.evt.{item}.{what}
                if (message.Subject.Split('.') is [_, _, var item, var what]) waits = waits.Hear(item, what, message.Metadata!.Value.Timestamp);
            }
        }

        return (waits, end + 1);
    }
}
