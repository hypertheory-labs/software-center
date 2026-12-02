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
}
