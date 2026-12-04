using Alba;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Marten;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using NATS.Client.Core;
using NATS.Client.JetStream;
using PeopleMessages;
using ServiceDefaults;
using Testcontainers.PostgreSql;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

// ReSharper disable ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract

namespace VendorManagement.Tests;

/// <summary>The real service, on a throwaway Postgres and a throwaway NATS.</summary>
public class VendorManagementHost : IAsyncLifetime
{
    public IAlbaHost Host { get; private set; } = null!;

    private readonly PostgreSqlContainer _postgresContainer = new PostgreSqlBuilder($"postgres:{StandIns.Postgres}").Build();

    private readonly IContainer _natsContainer = new ContainerBuilder($"nats:{StandIns.Nats}")
        .WithCommand("-js")
        .WithPortBinding(4222, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Server is ready"))
        .Build();

    /// <summary>Plays Accounts Payable. It says yes, unless a spec says otherwise about its own vendor.</summary>
    public WireMockServer Payables { get; } = WireMockServer.Start();

    public static string AccountFor(Guid vendorId) => $"AP-{vendorId:N}";

    private string NatsUrl => $"nats://{_natsContainer.Hostname}:{_natsContainer.GetMappedPublicPort(4222)}";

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

        Payables.Given(Request.Create().UsingPut().WithPath("/vendor-accounts/*")).AtPriority(100)
            .RespondWith(Response.Create().WithBodyAsJson(request =>
                new { accountNumber = AccountFor(Guid.Parse(request.PathSegments[1])) }));

        Host = await AlbaHost.For<Program>(web => web.ConfigureServices(services =>
                // What we'd have asked the identity provider for. Every check of a token is the service's own.
                services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme,
                    options => options.Configuration = Tokens.Provider)))
            .WithConfiguration("ConnectionStrings:software", _postgresContainer.GetConnectionString())
            .WithConfiguration("ConnectionStrings:nats",
                NatsUrl)
            .WithConfiguration("services:accounts-payable:http:0", Payables.Url!)
            .StartAsync();

        await PeopleSays("mary", 2, Role.Manager);
        await PeopleSays("sue", 2, Role.Manager);
        await PeopleSays("earl", 2, Role.Member);
    }

    /// <summary>Puts on NATS what People does when somebody's role changes, and waits until we've heard.</summary>
    public async Task PeopleSays(string sub, int version, Role role)
    {
        await using var nats = new NatsConnection(new NatsOpts { Url = NatsUrl });
        var id = UserId.FromSub(sub);
        (await new NatsJSContext(nats).PublishAsync($"people.evt.{id}.role",
            JsonSerializer.SerializeToUtf8Bytes(new PersonSummary(id, version, role)),
            headers: new NatsHeaders
            {
                ["id"] = Guid.NewGuid().ToString(),
                ["message-type"] = typeof(PersonSummary).FullName,
                ["content-type"] = "application/json",
            })).EnsureSuccess();

        await using var session = Host.Services.GetRequiredService<IDocumentStore>().QuerySession();
        for (var attempt = 0; (await session.LoadAsync<PersonRole>(id))?.Role != role; attempt++)
        {
            Assert.True(attempt < 50, $"{sub} never became a {role}.");
            await Task.Delay(100);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Host is not null)
        {
            await Host.StopAsync();
            Host.Dispose();
        }

        Payables.Dispose();
        await _postgresContainer.DisposeAsync();
        await _natsContainer.DisposeAsync();
    }
}
