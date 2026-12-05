using System.Text.Json;
using Alba;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;
using People.Tests;
using PeopleMessages;
using ServiceDefaults;
using JasperFx.Core;
using Testcontainers.PostgreSql;
using VendorManagement.Tests;
using Wolverine.Persistence.Durability;
using Wolverine.Persistence.Durability.DeadLetterManagement;

[assembly: AssemblyFixture(typeof(PeopleHost))]

namespace People.Tests;

/// <summary>The real service, on a throwaway Postgres and NATS. The tests only use what's outside it: NATS, and HTTP.</summary>
/// <remarks>
/// WHY not hand it messages through Wolverine, as most of the other services' tests do: then they'd pass if it were listening in the wrong
/// place (notes/guides/what-a-test-is-for.md).
/// </remarks>
public class PeopleHost : IAsyncLifetime
{
    public IAlbaHost Host { get; private set; } = null!;

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder($"postgres:{StandIns.Postgres}").Build();

    private readonly IContainer _nats = new ContainerBuilder($"nats:{StandIns.Nats}")
        .WithCommand("-js")
        .WithPortBinding(4222, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Server is ready"))
        .Build();

    public string NatsUrl => $"nats://{_nats.Hostname}:{_nats.GetMappedPublicPort(4222)}";

    private NatsConnection _connection = null!;
    private NatsJSContext JetStream => new(_connection);

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _nats.StartAsync());
        await NatsStreams.Create(NatsUrl);
        _connection = new NatsConnection(new NatsOpts { Url = NatsUrl });

        Host = await AlbaHost.For<Program>(web => web.ConfigureServices(services =>
                // What we'd have asked the identity provider for. Every check of a token is the service's own.
                services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme,
                    options => options.Configuration = Tokens.Provider)))
            .WithConfiguration("ConnectionStrings:people-db", _postgres.GetConnectionString())
            .WithConfiguration("ConnectionStrings:nats", NatsUrl)
            .WithConfiguration("FirstAdmin", "admin")
            .StartAsync();

        await TurnsUp("admin");
        await Told("admin", 1);
    }

    /// <summary>Puts on NATS what the BFF does when somebody signs in.</summary>
    public Task TurnsUp(string sub) =>
        NatsMessages.Put(NatsUrl, "people-arrivals.turned-up", new PersonTurnedUp(sub, sub));

    /// <summary>Puts on NATS what the BFF does when the admin changes somebody's role.</summary>
    public Task Asks(ChangeRole change) => NatsMessages.Put(NatsUrl, "people.cmd.change-role", change);

    /// <summary>People's answer to a request: null for a yes, or why not. Every answer it's sent, if it's sent more than one.</summary>
    public async Task<IReadOnlyList<RoleRejection?>> Answers(Guid requestId, int count = 1)
    {
        for (var attempt = 0; ; attempt++)
        {
            var answers = (await NatsStreams.Read(NatsUrl, "PEOPLE-REQUESTS", $"people-requests.evt.{requestId}.>"))
                .Select(m => m.Subject.EndsWith(".accepted")
                    ? null
                    : JsonSerializer.Deserialize<RoleChangeRejected>(m.Data.Span, JsonSerializerOptions.Web)!.Reason as RoleRejection?)
                .ToList();
            if (answers.Count >= count) return answers;
            if (attempt == 100) throw new TimeoutException($"People never answered {requestId}.");
            await Task.Delay(50);
        }
    }

    /// <summary>What everyone's been told about somebody, oldest first, once there are this many.</summary>
    public async Task<IReadOnlyList<PersonSummary>> Told(string sub, int count)
    {
        for (var attempt = 0; ; attempt++)
        {
            var told = new List<PersonSummary>();
            var consumer = await JetStream.CreateOrderedConsumerAsync("PEOPLE",
                new NatsJSOrderedConsumerOpts { FilterSubjects = [$"people.evt.{UserId.FromSub(sub)}.role"] });
            await foreach (var message in consumer.FetchNoWaitAsync<byte[]>(new NatsJSFetchOpts { MaxMsgs = 100 }))
                told.Add(JsonSerializer.Deserialize<PersonSummary>(message.Data!, JsonSerializerOptions.Web)!);
            if (told.Count >= count || attempt == 50) return told;
            await Task.Delay(100);
        }
    }

    /// <summary>How many arrivals NATS still has.</summary>
    public async Task<long> ArrivalsKept() =>
        (await JetStream.GetStreamAsync("PEOPLE-ARRIVALS", new StreamInfoRequest())).Info.State.Messages;

    /// <summary>Messages it couldn't handle, however often it tried.</summary>
    public async Task<IReadOnlyList<string>> GivenUpOn() =>
        [.. (await Host.Services.GetRequiredService<IMessageStore>().DeadLetters.QueryAsync(new DeadLetterEnvelopeQuery(TimeRange.AllTime()), default))
            .Envelopes.Select(e => $"{e.MessageType}: {e.ExceptionMessage}")];

    public async ValueTask DisposeAsync()
    {
        if (Host is not null) await Host.DisposeAsync();
        if (_connection is not null) await _connection.DisposeAsync();
        await _postgres.DisposeAsync();
        await _nats.DisposeAsync();
    }
}
