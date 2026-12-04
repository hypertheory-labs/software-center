using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using Alba;
using Bff.Yarp.Tests;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.JetStream.Models;
using PeopleMessages;
using ServiceDefaults;
using Testcontainers.PostgreSql;
using WireMock.Server;

[assembly: AssemblyFixture(typeof(BffHost))]

namespace Bff.Yarp.Tests;

/// <summary>The real BFF, on a throwaway Postgres and NATS. The tests play the other services.</summary>
public class BffHost : IAsyncLifetime
{
    /// <summary>Where the identity provider would sign you out, if there were one.</summary>
    public const string EndSession = "https://identity.test/endsession";

    public IAlbaHost Host { get; private set; } = null!;

    /// <summary>Plays the vendors service, for what we forward to it, and the identity provider's token endpoint.</summary>
    public WireMockServer Elsewhere { get; } = WireMockServer.Start();

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder($"postgres:{StandIns.Postgres}").Build();

    private readonly IContainer _nats = new ContainerBuilder($"nats:{StandIns.Nats}")
        .WithCommand("-js")
        .WithPortBinding(4222, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Server is ready"))
        .Build();

    private string NatsUrl => $"nats://{_nats.Hostname}:{_nats.GetMappedPublicPort(4222)}";

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _nats.StartAsync());

        await NatsStreams.Create(NatsUrl);

        Host = await AlbaHost.For<Program>(web => web.ConfigureServices(services =>
            {
                // Who's signed in comes from a header, in place of the cookie. Everything after
                // that (policies, and what a 401 looks like) is the app's own.
                services.PostConfigure<AuthenticationOptions>(options =>
                    options.SchemeMap[CookieAuthenticationDefaults.AuthenticationScheme].HandlerType = typeof(HeaderSignIn));
                services.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
                    options.Configuration = new OpenIdConnectConfiguration
                    {
                        Issuer = "https://identity.test",
                        EndSessionEndpoint = EndSession,
                        TokenEndpoint = $"{Elsewhere.Url}/token",
                    });
            }))
            .WithConfiguration("ConnectionStrings:bff-db", _postgres.GetConnectionString())
            .WithConfiguration("ConnectionStrings:nats", NatsUrl)
            .WithConfiguration("services:vendors:http:0", Elsewhere.Url!)
            .WithConfiguration("Authentication:Schemes:OpenIdConnect:Authority", "http://localhost:1")
            .StartAsync();

        await PeopleSaysWhoEveryoneIs();
    }

    /// <summary>Mary and Sue are managers, and Earl's a member. Anyone else is a newcomer.</summary>
    public async Task PeopleSaysWhoEveryoneIs()
    {
        await PeopleSays("mary", 2, Role.Manager);
        await PeopleSays("sue", 2, Role.Manager);
        await PeopleSays("earl", 2, Role.Member);
    }

    /// <summary>Puts on NATS what People does when somebody's role changes, and waits until their next request would know.</summary>
    /// <param name="orElse">What they are afterwards, if it's not what People said, because that was old news.</param>
    public async Task PeopleSays(string sub, int version, Role role, Role? orElse = null)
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

        for (var attempt = 0; await RoleOf(sub) != (orElse ?? role).ToString(); attempt++)
        {
            Assert.True(attempt < 50, $"{sub} never became a {orElse ?? role}.");
            await Task.Delay(100);
        }
    }

    /// <summary>What their page is told they can do.</summary>
    public async Task<string?> RoleOf(string who)
    {
        var result = await Host.Scenario(s =>
        {
            s.Get.Url("/api/user");
            s.WithRequestHeader(HeaderSignIn.Header, who);
        });
        return result.ReadAsJson<JsonElement>().GetProperty("claims").EnumerateArray()
            .SingleOrDefault(c => c.GetProperty("type").GetString() == "role").GetProperty("value").GetString();
    }

    /// <summary>The commands sent for a request, once there are this many.</summary>
    public async Task<IReadOnlyList<JsonElement>> CommandsFor(
        Guid requestId, int count, string stream = "VENDORS", string subject = "vendors.cmd.create")
    {
        await using var nats = new NatsConnection(new NatsOpts { Url = NatsUrl });
        var jetStream = new NatsJSContext(nats);
        for (var attempt = 0; ; attempt++)
        {
            var found = new List<JsonElement>();
            var consumer = await jetStream.CreateOrderedConsumerAsync(stream,
                new NatsJSOrderedConsumerOpts { FilterSubjects = [subject] });
            await foreach (var message in consumer.FetchNoWaitAsync<byte[]>(new NatsJSFetchOpts { MaxMsgs = 1000 }))
            {
                var body = JsonDocument.Parse(message.Data!).RootElement;
                if (body.GetProperty("requestId").GetGuid() == requestId) found.Add(body);
            }

            if (found.Count >= count || attempt == 50) return found;
            await Task.Delay(100);
        }
    }

    /// <summary>What we told People this person is called. Null if we never said they'd signed in.</summary>
    public async Task<string?> NameOfWhoTurnedUp(string sub)
    {
        await using var nats = new NatsConnection(new NatsOpts { Url = NatsUrl });
        // Each message is only given out once, and nobody else here is listening.
        var people = await new NatsJSContext(nats).CreateOrUpdateConsumerAsync("PEOPLE-ARRIVALS", new ConsumerConfig("people-api"));
        await foreach (var message in people.FetchAsync<byte[]>(new NatsJSFetchOpts { MaxMsgs = 100, Expires = TimeSpan.FromSeconds(5) }))
        {
            await message.AckAsync();
            var who = JsonSerializer.Deserialize<PersonTurnedUp>(message.Data!, JsonSerializerOptions.Web)!;
            if (who.Sub == sub) return who.Name;
        }

        return null;
    }

    public async ValueTask DisposeAsync()
    {
        if (Host is not null)
        {
            await Host.StopAsync();
            Host.Dispose();
        }

        Elsewhere.Dispose();
        await _postgres.DisposeAsync();
        await _nats.DisposeAsync();
    }
}

/// <summary>"X-Test-User: mary" is mary. No header, nobody.</summary>
/// <remarks>"mary Admin" is mary, with a role in her token that isn't ours to believe.</remarks>
public class HeaderSignIn(IOptionsMonitor<CookieAuthenticationOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : CookieAuthenticationHandler(options, logger, encoder)
{
    public const string Header = "X-Test-User";

    /// <summary>When the cookie would expire. Without it, never.</summary>
    public const string Until = "X-Test-Until";

    /// <summary>The access token we're keeping for them. With "expired" on the end, it's time for a new one.</summary>
    public const string Token = "X-Test-Token";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Request.Headers[Header].ToString().Split(' ') is not [{ Length: > 0 } sub, .. var roles])
            return Task.FromResult(AuthenticateResult.NoResult());
        var identity = new ClaimsIdentity([new Claim("sub", sub), .. roles.Select(r => new Claim("role", r))], Scheme.Name);
        var properties = new AuthenticationProperties
        {
            ExpiresUtc = DateTimeOffset.TryParse(Request.Headers[Until], out var until) ? until : null,
        };
        if (Request.Headers[Token].ToString().Split(' ') is [{ Length: > 0 } token, .. var rest])
            properties.StoreTokens([
                new() { Name = "access_token", Value = token },
                new() { Name = "token_type", Value = "Bearer" },
                new() { Name = "refresh_token", Value = $"refresh-{token}" },
                new() { Name = "expires_at", Value = DateTimeOffset.UtcNow.AddHours(rest is ["expired"] ? -1 : 1).ToString("o") },
            ]);
        return Task.FromResult(AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identity), properties, Scheme.Name)));
    }
}
