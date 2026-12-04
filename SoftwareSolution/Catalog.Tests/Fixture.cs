using Alba;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using NATS.Client.Core;
using NATS.Client.JetStream;
using Testcontainers.PostgreSql;

// ReSharper disable ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract

namespace Catalog.Tests;

/// <summary>The real service, on a throwaway Postgres and a throwaway NATS.</summary>
public class CatalogHost : IAsyncLifetime
{
    public IAlbaHost Host { get; private set; } = null!;

    private readonly PostgreSqlContainer _postgresContainer = new PostgreSqlBuilder($"postgres:{StandIns.Postgres}").Build();

    private readonly IContainer _natsContainer = new ContainerBuilder($"nats:{StandIns.Nats}")
        .WithCommand("-js")
        .WithPortBinding(4222, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Server is ready"))
        .Build();

    private string NatsUrl => $"nats://{_natsContainer.Hostname}:{_natsContainer.GetMappedPublicPort(4222)}";

    /// <summary>Puts a message on NATS, the way another of our services would.</summary>
    public Task Put(string subject, object message) => NatsMessages.Put(NatsUrl, subject, message);

    /// <summary>What's in a JetStream stream under a subject, oldest first, once there are this many.</summary>
    /// <remarks>
    /// WHY read NATS, and not Bobcat's ThenMessageSent: for a message whose subject is computed
    /// (PublishMessagesToNatsSubject), it says "scheduled, not sent" even though the message
    /// arrives at once (WolverineFx.Bobcat 6.67.0; see issue #1). And the
    /// subjects are the contract with the BFF, so they're worth testing.
    /// </remarks>
    public async Task<IReadOnlyList<(string Subject, JsonElement Body)>> Published(string stream, string subject, int count)
    {
        await using var nats = new NatsConnection(new NatsOpts { Url = NatsUrl });
        var jetStream = new NatsJSContext(nats);
        for (var attempt = 0; ; attempt++)
        {
            var found = new List<(string, JsonElement)>();
            var consumer = await jetStream.CreateOrderedConsumerAsync(stream,
                new NatsJSOrderedConsumerOpts { FilterSubjects = [subject] });
            await foreach (var message in consumer.FetchNoWaitAsync<byte[]>(new NatsJSFetchOpts { MaxMsgs = 100 }))
                found.Add((message.Subject, JsonDocument.Parse(message.Data!).RootElement));
            if (found.Count >= count || attempt == 50) return found;
            await Task.Delay(100);
        }
    }

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(
            _postgresContainer.StartAsync(TestContext.Current.CancellationToken),
            _natsContainer.StartAsync(TestContext.Current.CancellationToken));

        await NatsStreams.Create(NatsUrl);

        Host = await AlbaHost.For<Program>()
            .WithConfiguration("ConnectionStrings:catalog-db", _postgresContainer.GetConnectionString())
            .WithConfiguration("ConnectionStrings:nats",
                NatsUrl)
            .StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (Host is not null)
        {
            await Host.StopAsync();
            Host.Dispose();
        }

        await _postgresContainer.DisposeAsync();
        await _natsContainer.DisposeAsync();
    }
}
