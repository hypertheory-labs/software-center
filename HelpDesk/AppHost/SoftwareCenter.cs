using System.Text.Json;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using NATS.Client.Core;
using NATS.Client.JetStream;

/// <summary>
/// A stand-in for the Software Center, when the help desk runs alone: three buttons on NATS, in the dashboard.
/// They send what contracts/help-desk.md says they send, as plain JSON. No Wolverine, and no header saying what it is,
/// so nothing here can come to depend on how the Software Center sends things.
/// </summary>
/// <remarks>
/// WHY the ids never change: pressing a button twice should change nothing.
/// WHY "Send an old version" breaks the contract on purpose: to see that we keep the newer one. The stream keeps only the
/// latest for each title, though, so afterwards the stream holds the old one, and a reader starting from scratch would
/// believe it. So would pressing "Publish some titles" after "Retire one". A sender that breaks its promise hurts new
/// readers, not old ones.
/// </remarks>
public static class SoftwareCenter
{
    private static readonly Guid Rider = Guid.Parse("de5c0000-0000-4000-8000-000000000001");

    private static readonly Title[] Titles =
    [
        new(Rider, 2, "Rider", "2026.3", "JetBrains", true),
        new(Guid.Parse("de5c0000-0000-4000-8000-000000000002"), 2, "Visual Studio Code", "1.120", "Microsoft", true),
        new(Guid.Parse("de5c0000-0000-4000-8000-000000000003"), 2, "Docker Desktop", "4.70", "Docker", true),
        new(Guid.Parse("de5c0000-0000-4000-8000-000000000004"), 2, "Polecat", "5.49", "JasperFx", true),
        new(Guid.Parse("de5c0000-0000-4000-8000-000000000005"), 2, "Postman", "11.60", "Postman", true),
    ];

    public static IResourceBuilder<T> WithSoftwareCenterStandIn<T>(this IResourceBuilder<T> nats) where T : IResourceWithConnectionString =>
        nats.Button(nats, "publish-titles", "Publish some titles",
                "As the Software Center would, when they're approved. Pressing it twice does no harm.", "Add", Titles,
                "Five titles are on software-center.titles.")
            .Button(nats, "retire-title", "Retire one",
                "Rider, a version higher, and no longer supported.", "Delete", [Titles[0] with { Version = 3, Supported = false }],
                "Rider is retired, at version 3.")
            .Button(nats, "send-old-title", "Send an old version",
                "Rider at version 1, which is older than any we've sent. The help desk should keep what it has.", "History",
                [Titles[0] with { Version = 1, Release = "2025.1" }],
                "Rider 2025.1, at version 1, is on the stream now.");

    private static IResourceBuilder<T> Button<T>(this IResourceBuilder<T> resource, IResourceBuilder<T> nats, string name,
        string displayName, string description, string icon, Title[] titles, string done) where T : IResourceWithConnectionString =>
        resource.WithCommand(name, displayName,
            async context =>
            {
                var url = await nats.Resource.ConnectionStringExpression.GetValueAsync(context.CancellationToken)
                    ?? throw new InvalidOperationException("NATS has no address yet.");
                await Publish(url, titles, context.CancellationToken);
                return CommandResults.Success(done);
            },
            new CommandOptions
            {
                Description = description,
                IconName = icon,
                UpdateState = context => context.ResourceSnapshot.HealthStatus is HealthStatus.Healthy
                    ? ResourceCommandState.Enabled
                    : ResourceCommandState.Disabled,
            });

    private static async Task Publish(string url, Title[] titles, CancellationToken cancellation)
    {
        var uri = new Uri(url);
        var login = uri.UserInfo.Split(':', 2);
        await using var connection = new NatsConnection(new NatsOpts
        {
            Url = $"{uri.Scheme}://{uri.Host}:{uri.Port}",
            AuthOpts = new NatsAuthOpts { Username = Uri.UnescapeDataString(login[0]), Password = Uri.UnescapeDataString(login[1]) },
        });
        var jetStream = new NatsJSContext(connection);
        foreach (var title in titles)
        {
            var ack = await jetStream.PublishAsync($"software-center.titles.{title.Id}", JsonSerializer.SerializeToUtf8Bytes(title, Json),
                cancellationToken: cancellation);
            ack.EnsureSuccess(); // the stream has it
        }
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>The contract's JSON, and nothing of the help desk's: a stand-in shouldn't know its types.</summary>
    private record Title(Guid Id, int Version, [property: System.Text.Json.Serialization.JsonPropertyName("title")] string Name,
        string Release, string Vendor, bool Supported);
}
