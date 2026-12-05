using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Alba;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.Extensions.DependencyInjection;
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;
using Polecat;
using Testcontainers.MsSql;

namespace Issues.Tests;

/// <summary>The real service, on a throwaway SQL Server and a throwaway NATS.</summary>
public class IssuesHost : IAsyncLifetime
{
    public IAlbaHost Host { get; private set; } = null!;

    private readonly MsSqlContainer _sqlContainer = new MsSqlBuilder($"mcr.microsoft.com/mssql/server:{StandIns.SqlServer}").Build();

    private readonly IContainer _natsContainer = new ContainerBuilder($"nats:{StandIns.Nats}")
        .WithCommand("-js")
        .WithPortBinding(4222, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Server is ready"))
        .Build();

    private string NatsUrl => $"nats://{_natsContainer.Hostname}:{_natsContainer.GetMappedPublicPort(4222)}";

    /// <summary>Puts JSON on a subject, the way anyone could: no Wolverine, and only the headers given.</summary>
    public async Task Put(string subject, string json, NatsHeaders? headers = null)
    {
        await using var nats = new NatsConnection(new NatsOpts { Url = NatsUrl });
        (await new NatsJSContext(nats).PublishAsync(subject, Encoding.UTF8.GetBytes(json), headers: headers)).EnsureSuccess();
    }

    /// <summary>What we've kept about a title, after a few seconds. Null if nothing.</summary>
    /// <param name="until">Keep looking until it says this. Something older may be there first.</param>
    public async Task<Title?> Kept(Guid id, Func<Title, bool>? until = null)
    {
        Title? title = null;
        for (var attempt = 0; attempt < 50; attempt++)
        {
            await using var session = Host.Services.GetRequiredService<IDocumentStore>().QuerySession();
            title = await session.LoadAsync<Title>(id);
            if (title is not null && (until is null || until(title))) return title;
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
        return until is null ? title : null;
    }

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(
            _sqlContainer.StartAsync(TestContext.Current.CancellationToken),
            _natsContainer.StartAsync(TestContext.Current.CancellationToken));

        await CreateStreams();

        Host = await AlbaHost.For<Program>()
            .WithConfiguration("ConnectionStrings:issues-db", _sqlContainer.GetConnectionString())
            .WithConfiguration("ConnectionStrings:nats", NatsUrl)
            .StartAsync();
    }

    /// <summary>The same streams the AppHost makes, from the same files (nats-data/streams).</summary>
    private async Task CreateStreams()
    {
        var asNatsWritesIt = new JsonSerializerOptions { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) } };
        await using var nats = new NatsConnection(new NatsOpts { Url = NatsUrl });
        var jetStream = new NatsJSContext(nats);
        foreach (var file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "streams"), "*.json"))
            await jetStream.CreateStreamAsync(JsonSerializer.Deserialize<StreamConfig>(await File.ReadAllTextAsync(file), asNatsWritesIt)!);
    }

    public async ValueTask DisposeAsync()
    {
        if (Host is not null)
        {
            await Host.StopAsync();
            Host.Dispose();
        }

        await _sqlContainer.DisposeAsync();
        await _natsContainer.DisposeAsync();
    }
}
