using Alba;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NATS.Client.Core;
using NATS.Client.JetStream;

namespace Waiting.Tests;

/// <summary>The real thing, and a NATS for each test, because it reads everything there's ever been.</summary>
public class Listening : IAsyncLifetime
{
    private readonly IContainer _container = new ContainerBuilder($"nats:{StandIns.Nats}")
        .WithCommand("-js")
        .WithPortBinding(4222, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Server is ready"))
        .Build();

    private string NatsUrl => $"nats://{_container.Hostname}:{_container.GetMappedPublicPort(4222)}";

    public async ValueTask InitializeAsync() => await _container.StartAsync();
    public async ValueTask DisposeAsync() => await _container.DisposeAsync();

    [Fact]
    public async Task It_starts_late_and_still_knows_and_then_it_keeps_up()
    {
        await NatsStreams.Create(NatsUrl);
        await Announce("catalog.evt.a.proposed", "catalog.evt.b.proposed", "catalog.evt.a.approved");
        await Announce("catalog.cmd.review"); // not about what happened

        await using var app = await Start(NatsUrl);
        await Says(app, "Decided: 1.", "Still waiting: 1.");

        await Announce("catalog.evt.b.turneddown", "catalog.evt.c.proposed", "catalog.evt.c.proposed");
        await Says(app, "Decided: 2.", "Still waiting: 1.");
    }

    [Fact]
    public async Task It_reads_more_than_one_mouthful()
    {
        await NatsStreams.Create(NatsUrl);
        await Announce([.. Enumerable.Range(0, 2500).Select(i => $"catalog.evt.{i}.proposed")]);

        await using var app = await Start(NatsUrl);

        await Says(app, "Still waiting: 2500.");
    }

    [Fact]
    public async Task It_starts_before_NATS_does()
    {
        var url = NatsUrl; // a paused container won't say
        await _container.PauseAsync(TestContext.Current.CancellationToken);
        await using var app = await Start(url);
        Assert.Equal((503, "We can't hear the catalog, so we don't know. Try again in a moment."), await Ask(app));

        await _container.UnpauseAsync(TestContext.Current.CancellationToken);
        await NatsStreams.Create(NatsUrl);

        await Says(app, "Decided: 0.", "Still waiting: 0."); // now that's an answer
    }

    [Fact]
    public async Task If_nobody_is_there_it_goes_on_trying()
    {
        await using var app = await Start("nats://localhost:1");
        var stopping = app.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;

        await Task.Delay(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);

        Assert.False(stopping.IsCancellationRequested);
        Assert.Equal(503, (await Ask(app)).Status);
    }

    [Fact]
    public async Task When_it_stops_hearing_it_stops_answering_until_it_can()
    {
        await NatsStreams.Create(NatsUrl);
        await using var app = await Start(NatsUrl);
        await Says(app, "Still waiting: 0.");

        await _container.PauseAsync(TestContext.Current.CancellationToken);
        await Says(app, "We can't hear the catalog");

        await _container.UnpauseAsync(TestContext.Current.CancellationToken);
        await Announce("catalog.evt.a.proposed");
        await Says(app, "Still waiting: 1.");
    }

    private static Task<IAlbaHost> Start(string nats) => AlbaHost.For<Program>().WithConfiguration("ConnectionStrings:nats", nats).StartAsync();

    private async Task Announce(params string[] subjects)
    {
        await using var nats = new NatsConnection(new NatsOpts { Url = NatsUrl });
        var jetStream = new NatsJSContext(nats);
        foreach (var subject in subjects) (await jetStream.PublishAsync(subject, "{}")).EnsureSuccess();
    }

    private static async Task<(int Status, string Words)> Ask(IAlbaHost app)
    {
        var response = await app.Server.CreateClient().GetAsync("/", TestContext.Current.CancellationToken);
        return ((int)response.StatusCode, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    private static async Task Says(IAlbaHost app, params string[] words)
    {
        for (var attempt = 0; ; attempt++)
        {
            var said = (await Ask(app)).Words;
            if (words.All(said.Contains)) return;
            Assert.True(attempt < 200, $"It still says: {said}");
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
    }
}
