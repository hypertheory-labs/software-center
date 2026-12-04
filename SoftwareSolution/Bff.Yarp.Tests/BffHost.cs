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

/// <summary>"X-Test-User: mary SoftwareCenter Manager" is mary, with those roles. No header, nobody.</summary>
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
