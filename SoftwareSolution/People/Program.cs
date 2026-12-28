using System.Text.Json.Serialization;
using JasperFx;
using JasperFx.CodeGeneration;
using JasperFx.Events.Projections;
using Marten;
using NATS.Client.JetStream.Models;
using People;
using PeopleMessages;
using Wolverine;
using Wolverine.CritterWatch;
using Wolverine.Http;
using Wolverine.Http.Transport;
using Wolverine.Marten;
using Wolverine.Nats;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddNpgsqlDataSource("people-db");
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(new FirstAdmin(builder.Configuration["FirstAdmin"]));
builder.Services.CritterStackDefaults(critters =>
{
    critters.Development.GeneratedCodeMode = TypeLoadMode.Dynamic;
    critters.Production.GeneratedCodeMode = TypeLoadMode.Static; // written ahead, by build-release.sh
    critters.Production.AssertAllPreGeneratedTypesExist = true; // and if it wasn't, don't start
});
var critterWatch = builder.Configuration.GetSection("CritterWatch");
builder.UseWolverine(opts =>
{
    // Otherwise it guesses, and under test it can guess the test project and find no handlers.
    opts.ApplicationAssembly = typeof(Person).Assembly;
    // Wolverine 7 would put the signed-in name on every message we send, and in Marten. Who asked is in the message,
    // and nothing checks a header (guides/passing-on-who-you-are.md).
    opts.EnableRelayOfUserName = false;

    opts.UseNats(builder.Configuration.GetConnectionString("nats") ?? throw new Exception("No connection string for nats"))
        .AutoProvision()
        .UseJetStream(_ => { }); // the streams are in nats-data/streams

    // CritterWatch, if the AppHost says where it is: what we tell it, and where it can ask us things.
    if (critterWatch["Console"] is { } console)
    {
        opts.UseHttpTransport();
        opts.AddCritterWatchMonitoring(new Uri(console), new Uri(critterWatch["AskMe"]!));
    }

    // This stream forgets a message once we have it, so it has to be given to us from the start.
    opts.ListenToNatsSubject("people-arrivals.>")
        .UseJetStream("PEOPLE-ARRIVALS", "people-api")
        .DeliverFrom(ConsumerConfigDeliverPolicy.All);
    opts.ListenToNatsSubject("people.cmd.>").UseJetStream("PEOPLE-COMMANDS", "people-api");
    opts.PublishMessagesToNatsSubject<RoleChangeAccepted>(a => $"people-requests.evt.{a.RequestId}.accepted")
        .UseJetStream("PEOPLE-REQUESTS");
    opts.PublishMessagesToNatsSubject<RoleChangeRejected>(r => $"people-requests.evt.{r.RequestId}.rejected")
        .UseJetStream("PEOPLE-REQUESTS");
    opts.PublishMessagesToNatsSubject<PersonSummary>(p => $"people.evt.{p.Id}.role").UseJetStream("PEOPLE");

    // Saved together, then sent; and a message is saved before NATS is told we have it (see VendorManagement).
    opts.Policies.AutoApplyTransactions();
    opts.Policies.UseDurableOutboxOnAllSendingEndpoints();
    opts.Policies.UseDurableInboxOnAllListeners();
});

builder.Services.AddMarten(opts =>
    {
        opts.Projections.Snapshot<Person>(SnapshotLifecycle.Inline);
        opts.Schema.For<RoleAnswer>(); // what we said to each request (ChangingRoles.cs)
    })
    .UseNpgsqlDataSource()
    .UseLightweightSessions()
    .IntegrateWithWolverine();

// Who's asking is in the token. What they can do isn't: that's ours to know.
builder.Services.AddAuthentication().AddJwtBearer();
builder.Services.AddAuthorization();
builder.Services.ConfigureHttpJsonOptions(json => json.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddWolverineHttp();

var app = builder.Build();
app.MapDefaultEndpoints();
// Takes messages from anyone who can reach it, so it's only here when there's a CritterWatch.
if (critterWatch["AskMe"] is not null) app.MapWolverineHttpTransportEndpoints();
app.MapWolverineEndpoints();

return await app.RunJasperFxCommands(args);
