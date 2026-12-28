using HelpDeskBridge;
using JasperFx;
using JasperFx.CodeGeneration;
using Marten;
using NATS.Client.JetStream.Models;
using Wolverine;
using Wolverine.CritterWatch;
using Wolverine.Http;
using Wolverine.Http.Transport;
using Wolverine.Marten;
using Wolverine.Nats;

// What the help desk was promised (published/titles.md), from what the catalog and the vendors tell everyone.
// Nobody of ours knows it's here.
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddNpgsqlDataSource("help-desk-bridge-db");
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
    opts.ApplicationAssembly = typeof(Shelf).Assembly;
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

    // Both from the first one ever, so an empty database fills itself, and the help desk is told it all again.
    opts.ListenToNatsSubject("catalog.evt.>")
        .UseJetStream("CATALOG", "help-desk-bridge-items")
        .DeliverFrom(ConsumerConfigDeliverPolicy.All);
    opts.ListenToNatsSubject("vendors.evt.*.created")
        .UseJetStream("VENDORS", "help-desk-bridge-vendors")
        .DeliverFrom(ConsumerConfigDeliverPolicy.All);

    // The one thing we promised. The stream keeps the latest for each title.
    opts.PublishMessagesToNatsSubject<SoftwareTitle>(t => $"software-center.titles.{t.Id}")
        .UseJetStream("SOFTWARE-CENTER-TITLES");

    opts.Policies.AutoApplyTransactions();
    opts.Policies.UseDurableOutboxOnAllSendingEndpoints();
    opts.Policies.UseDurableInboxOnAllListeners();
});

builder.Services.AddMarten(opts => opts.Schema.For<Shelf>().UseOptimisticConcurrency(true))
    .UseNpgsqlDataSource()
    .UseLightweightSessions()
    .IntegrateWithWolverine();

builder.Services.AddWolverineHttp(); // only for CritterWatch

var app = builder.Build();
app.MapDefaultEndpoints();
// Takes messages from anyone who can reach it, so it's only here when there's a CritterWatch.
if (critterWatch["AskMe"] is not null) app.MapWolverineHttpTransportEndpoints();

return await app.RunJasperFxCommands(args);
