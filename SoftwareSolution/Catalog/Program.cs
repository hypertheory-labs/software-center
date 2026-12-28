using JasperFx.CodeGeneration;
using Catalog;
using CatalogMessages;
using JasperFx;
using JasperFx.Events.Projections;
using Marten;
using NATS.Client.JetStream.Models;
using Wolverine;
using Wolverine.CritterWatch;
using Wolverine.Http;
using Wolverine.Http.Transport;
using Wolverine.Marten;
using Wolverine.Nats;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddNpgsqlDataSource("catalog-db");
builder.Services.AddSingleton(TimeProvider.System);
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
    opts.ApplicationAssembly = typeof(CatalogItem).Assembly;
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

    // Nobody else may read these, and NATS forgets each one once it's handled (a work queue).
    opts.ListenToNatsSubject("catalog.cmd.>").UseJetStream("CATALOG-COMMANDS", "catalog-api");

    // Which vendors can be paid, from the first one ever (PayableVendors.cs). Nothing else about them.
    opts.ListenToNatsSubject("vendors.evt.*.payable")
        .UseJetStream("VENDORS", "catalog-payable-vendors")
        .DeliverFrom(ConsumerConfigDeliverPolicy.All);

    opts.PublishMessagesToNatsSubject<CatalogRequestAccepted>(a => $"catalog-requests.evt.{a.RequestId}.accepted")
        .UseJetStream("CATALOG-REQUESTS");
    opts.PublishMessagesToNatsSubject<CatalogRequestRejected>(r => $"catalog-requests.evt.{r.RequestId}.rejected")
        .UseJetStream("CATALOG-REQUESTS");
    opts.PublishMessagesToNatsSubject<CatalogItemSummary>(i => $"catalog.evt.{i.Id}.{i.Status.ToString().ToLowerInvariant()}")
        .UseJetStream("CATALOG");

    // To VendorManagement, about a removal. Not under catalog.evt, which is for everyone.
    opts.PublishMessagesToNatsSubject<VendorIsClosed>(v => $"catalog.closing.{v.RemovalId}.closed").UseJetStream("CATALOG");
    opts.PublishMessagesToNatsSubject<VendorHasItems>(v => $"catalog.closing.{v.RemovalId}.has-items").UseJetStream("CATALOG");

    // The item and what we say about it are saved together, then it's said.
    opts.Policies.AutoApplyTransactions();
    // (Only for JetStream, so every Publish above says which stream. Without that there's no outbox, and nothing says so.)
    opts.Policies.UseDurableOutboxOnAllSendingEndpoints();
    // And a message is saved before NATS is told we have it. Otherwise a crash loses whatever we'd taken
    // and not got to yet.
    opts.Policies.UseDurableInboxOnAllListeners();
});

builder.Services.AddMarten(opts =>
    {
        opts.Projections.Snapshot<CatalogItem>(SnapshotLifecycle.Inline);

        // Whether a vendor may have new items spans all of its items' streams (ClosingVendors.cs).
        opts.Events.RegisterTagType<OfVendor>("of_vendor").ForAggregate<VendorItems>();
        opts.Events.TagWith<ItemProposed>(e => new OfVendor(e.VendorId));
        opts.Events.TagWith<ItemTurnedDown>(e => new OfVendor(e.VendorId));
        opts.Events.TagWith<ItemRetired>(e => new OfVendor(e.VendorId));
        opts.Events.TagWith<VendorClosed>(e => new OfVendor(e.VendorId));
        opts.Events.TagWith<VendorReopened>(e => new OfVendor(e.VendorId));
    })
    .UseNpgsqlDataSource()
    .UseLightweightSessions()
    .IntegrateWithWolverine();

builder.Services.AddWolverineHttp(); // only for CritterWatch

var app = builder.Build();
app.MapDefaultEndpoints();
// Takes messages from anyone who can reach it, so it's only here when there's a CritterWatch.
if (critterWatch["AskMe"] is not null) app.MapWolverineHttpTransportEndpoints();

return await app.RunJasperFxCommands(args);
