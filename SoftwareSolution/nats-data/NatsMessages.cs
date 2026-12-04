using System.Text.Json;
using NATS.Client.Core;
using NATS.Client.JetStream;

/// <summary>For tests: puts a message on NATS, the way another of our services would.</summary>
internal static class NatsMessages
{
    public static async Task Put(string natsUrl, string subject, object message)
    {
        await using var nats = new NatsConnection(new NatsOpts { Url = natsUrl });
        (await new NatsJSContext(nats).PublishAsync(subject, JsonSerializer.SerializeToUtf8Bytes(message, message.GetType()),
            // What Wolverine needs, to know what it is.
            headers: new NatsHeaders
            {
                ["id"] = Guid.NewGuid().ToString(),
                ["message-type"] = message.GetType().FullName,
                ["content-type"] = "application/json",
            })).EnsureSuccess();
    }
}
