using System.Text.Json;
using System.Text.Json.Serialization;
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;

/// <summary>For tests: makes the same streams the AppHost does, from the same files (nats-data/streams).</summary>
internal static class NatsStreams
{
    private static readonly JsonSerializerOptions AsNatsWritesIt = new()
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    public static async Task Create(string natsUrl)
    {
        await using var nats = new NatsConnection(new NatsOpts { Url = natsUrl });
        var jetStream = new NatsJSContext(nats);
        foreach (var file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "streams"), "*.json"))
            await jetStream.CreateStreamAsync(JsonSerializer.Deserialize<StreamConfig>(await File.ReadAllTextAsync(file), AsNatsWritesIt)!);
    }

    /// <summary>What a stream has under a subject, oldest first, read one at a time by number.</summary>
    /// <remarks>
    /// WHY by number, and not with a consumer: a commands stream is a work queue, and it won't let anybody but its
    /// owner have a consumer. Asking for a message by its number isn't reading it, so it's allowed.
    /// </remarks>
    public static async Task<IReadOnlyList<(string Subject, ReadOnlyMemory<byte> Data)>> Read(string natsUrl, string stream, string subject)
    {
        await using var nats = new NatsConnection(new NatsOpts { Url = natsUrl });
        var messages = await new NatsJSContext(nats).GetStreamAsync(stream);
        var found = new List<(string, ReadOnlyMemory<byte>)>();
        for (ulong next = 1; ; )
        {
            StreamMsgGetResponse got;
            try { got = await messages.GetAsync(new StreamMsgGetRequest { Seq = next, NextBySubj = subject }); }
            catch (NatsJSApiException e) when (e.Error.Code == 404) { return found; }
            found.Add((got.Message.Subject, got.Message.Data));
            next = got.Message.Seq + 1;
        }
    }

    /// <summary>How many messages a stream still has.</summary>
    public static async Task<long> Kept(string natsUrl, string stream)
    {
        await using var nats = new NatsConnection(new NatsOpts { Url = natsUrl });
        return (await new NatsJSContext(nats).GetStreamAsync(stream)).Info.State.Messages;
    }

    /// <summary>Tries to listen to a subject as another service would. A commands stream says no, with this.</summary>
    public static async Task<NatsJSApiException?> ListenAsSomebodyElse(string natsUrl, string stream, string subject)
    {
        await using var nats = new NatsConnection(new NatsOpts { Url = natsUrl });
        try
        {
            await new NatsJSContext(nats).CreateOrUpdateConsumerAsync(stream, new ConsumerConfig("somebody-else") { FilterSubject = subject });
            return null;
        }
        catch (NatsJSApiException e) { return e; }
    }
}
