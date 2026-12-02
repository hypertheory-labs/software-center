using Wolverine.Configuration;
using Wolverine.Nats.Internal;
using Wolverine.Runtime;

/// <summary>For tests: which of a service's NATS endpoints could lose a message in a crash.</summary>
/// <remarks>
/// WHY a test: leaving UseJetStream off a Publish turns off its outbox, and nothing says so. Everything
/// works until something crashes.
/// </remarks>
internal static class NatsEndpoints
{
    public static string[] ThatCouldLoseMessages(IWolverineRuntime runtime) =>
    [
        .. runtime.Options.Transports.AllEndpoints().OfType<NatsEndpoint>()
            .Where(e => e.Role == EndpointRole.Application && !e.IsUsedForReplies) // we don't use its replies
            // Inline is fine for listening: NATS isn't told we have it until it's been handled.
            .Where(e => e.Mode != EndpointMode.Durable && !(e.IsListener && e.Mode == EndpointMode.Inline))
            .Select(e => $"{e.Uri} is {e.Mode}"),
    ];
}
