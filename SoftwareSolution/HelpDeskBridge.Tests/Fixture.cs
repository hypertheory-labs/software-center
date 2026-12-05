using System.Text.Json;
using Alba;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Testcontainers.PostgreSql;

// ReSharper disable ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract

namespace HelpDeskBridge.Tests;

/// <summary>The real service, on a throwaway Postgres and a throwaway NATS.</summary>
public class BridgeHost : IAsyncLifetime
{
    public IAlbaHost Host { get; private set; } = null!;

    private readonly PostgreSqlContainer _postgresContainer = new PostgreSqlBuilder($"postgres:{StandIns.Postgres}").Build();

    private readonly IContainer _natsContainer = new ContainerBuilder($"nats:{StandIns.Nats}")
        .WithCommand("-js")
        .WithPortBinding(4222, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Server is ready"))
        .Build();

    public string NatsUrl => $"nats://{_natsContainer.Hostname}:{_natsContainer.GetMappedPublicPort(4222)}";

    /// <summary>Puts a message on NATS, the way Catalog or VendorManagement would.</summary>
    public Task Put(string subject, object message) => NatsMessages.Put(NatsUrl, subject, message);

    /// <summary>What the help desk would find about a title now, as JSON. Null if there's nothing, after a few seconds.</summary>
    /// <param name="until">Keep looking until it says this. Something older may be there first.</param>
    public async Task<JsonElement?> Told(Guid titleId, Func<JsonElement, bool>? until = null)
    {
        for (var attempt = 0; attempt < 50; attempt++)
        {
            var kept = await NatsStreams.Read(NatsUrl, "SOFTWARE-CENTER-TITLES", $"software-center.titles.{titleId}");
            if (kept.Count > 0)
            {
                var title = JsonDocument.Parse(kept[^1].Data).RootElement;
                if (until is null || until(title)) return title;
            }
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
        return null;
    }

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(
            _postgresContainer.StartAsync(TestContext.Current.CancellationToken),
            _natsContainer.StartAsync(TestContext.Current.CancellationToken));

        await NatsStreams.Create(NatsUrl);

        Host = await AlbaHost.For<Program>()
            .WithConfiguration("ConnectionStrings:help-desk-bridge-db", _postgresContainer.GetConnectionString())
            .WithConfiguration("ConnectionStrings:nats", NatsUrl)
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
