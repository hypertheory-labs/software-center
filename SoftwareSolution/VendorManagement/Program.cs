using JasperFx.CodeGeneration;
using CatalogMessages;
using JasperFx;
using JasperFx.Events.Projections;
using Marten;
using NATS.Client.JetStream.Models;
using PeopleMessages;
using VendorManagement;
using VendorMessages;
using Wolverine;
using Wolverine.CritterWatch;
using Wolverine.Http;
using Wolverine.Http.Transport;
using Wolverine.Marten;
using Wolverine.Nats;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddNpgsqlDataSource("software");
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(new RemovalPatience(
    builder.Configuration.GetValue("RemovalPatience", TimeSpan.FromMinutes(1))));
// Wolverine does the trying again, because it remembers to after a restart. Two things retrying is one too many.
#pragma warning disable EXTEXP0001
builder.Services.AddHttpClient<AccountsPayable>(http =>
{
    http.BaseAddress = new Uri("http://accounts-payable");
    http.Timeout = TimeSpan.FromSeconds(10);
}).RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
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
    opts.ApplicationAssembly = typeof(Vendor).Assembly;
    // Wolverine 7 would put the signed-in name on every message we send, and in Marten. Who asked is in the message,
    // and nothing checks a header (guides/passing-on-who-you-are.md).
    opts.EnableRelayOfUserName = false;
    // Wolverine writes code that makes what a handler needs, and it can't see how a typed HttpClient is made. So
    // for this one, ask the container.
    opts.CodeGeneration.AlwaysUseServiceLocationFor<AccountsPayable>();

    opts.UseNats(builder.Configuration.GetConnectionString("nats") ??
                 throw new Exception("No connection string found"))
        .AutoProvision()
        .UseJetStream(_ => { }); // the streams are in nats-data/streams

    // CritterWatch, if the AppHost says where it is: what we tell it, and where it can ask us things.
    if (critterWatch["Console"] is { } console)
    {
        opts.UseHttpTransport();
        opts.AddCritterWatchMonitoring(new Uri(console), new Uri(critterWatch["AskMe"]!));
    }

    // What it's asked to do. Nobody else may read these, and NATS forgets each one once it's handled (a work queue).
    opts.ListenToNatsSubject("vendors.cmd.>")
        .UseJetStream("VENDOR-COMMANDS", "vendor-api");

    // What everyone can do (Roles.cs). From the first one ever, so we know about people from before we were here.
    opts.ListenToNatsSubject("people.evt.>")
        .UseJetStream("PEOPLE", "vendor-roles")
        .DeliverFrom(ConsumerConfigDeliverPolicy.All);

    // What Catalog says about a vendor we're removing (RemovingVendors.cs).
    opts.ListenToNatsSubject("catalog.closing.>")
        .UseJetStream("CATALOG", "vendor-removals");
    opts.PublishMessage<CloseVendor>().ToNatsSubject("catalog.cmd.close").UseJetStream("CATALOG-COMMANDS");
    opts.PublishMessage<ReopenVendor>().ToNatsSubject("catalog.cmd.reopen").UseJetStream("CATALOG-COMMANDS");
    // What we've told ourselves to do later is kept in the database, so a restart doesn't forget it.
    opts.LocalQueueFor<RemovalTookTooLong>().UseDurableInbox();
    opts.LocalQueueFor<OpenPayablesAccount>().UseDurableInbox();
    opts.LocalQueueFor<PayablesAccountIsOpen>().UseDurableInbox();

    opts.PublishMessagesToNatsSubject<VendorCreateAccepted>(v => $"vendor-requests.evt.{v.RequestId}.accepted")
        .UseJetStream("VENDOR-REQUESTS");
    opts.PublishMessagesToNatsSubject<VendorCreateRejected>(v => $"vendor-requests.evt.{v.RequestId}.rejected")
        .UseJetStream("VENDOR-REQUESTS");
    opts.PublishMessagesToNatsSubject<VendorSummary>(v => $"vendors.evt.{v.Id}.{(v.CanBePaid ? "payable" : "created")}")
        .UseJetStream("VENDORS");
    opts.PublishMessagesToNatsSubject<VendorRemoveAccepted>(v => $"vendor-requests.evt.{v.RequestId}.accepted")
        .UseJetStream("VENDOR-REQUESTS");
    opts.PublishMessagesToNatsSubject<VendorRemoveRejected>(v => $"vendor-requests.evt.{v.RequestId}.rejected")
        .UseJetStream("VENDOR-REQUESTS");
    opts.PublishMessagesToNatsSubject<VendorGone>(v => $"vendors.evt.{v.Id}.removed").UseJetStream("VENDORS");
    opts.PublishMessagesToNatsSubject<ContactChangeAccepted>(v => $"vendor-requests.evt.{v.RequestId}.accepted")
        .UseJetStream("VENDOR-REQUESTS");
    opts.PublishMessagesToNatsSubject<ContactChangeRejected>(v => $"vendor-requests.evt.{v.RequestId}.rejected")
        .UseJetStream("VENDOR-REQUESTS");

    // The vendor and the answer are saved together, then the answer is sent. A crash in
    // between sends it late, not never.
    opts.Policies.AutoApplyTransactions();
    // (Only for JetStream, so every Publish above says which stream. Without that there's no outbox, and nothing says so.)
    opts.Policies.UseDurableOutboxOnAllSendingEndpoints();
    // And a message is saved before NATS is told we have it. Otherwise a crash loses whatever we'd taken
    // and not got to yet.
    opts.Policies.UseDurableInboxOnAllListeners();
});

builder.Services.AddMarten(opts =>
    {
        opts.Projections.Snapshot<Vendor>(SnapshotLifecycle.Inline);
        opts.Schema.For<PersonRole>().UseNumericRevisions(true);

        // "One vendor per domain" spans streams, so it's a consistency boundary over every
        // event tagged with the domain (DCB), not a rule inside one vendor's stream.
        opts.Events.RegisterTagType<WebDomain>("web_domain").ForAggregate<DomainHolder>();
        opts.Events.TagWith<VendorAdded>(e => e.Domain);
        opts.Events.TagWith<VendorRefused>(e => e.Domain);
        opts.Events.TagWith<VendorRemoved>(e => e.Domain);
    }).UseNpgsqlDataSource()
    .UseLightweightSessions()
    .IntegrateWithWolverine();

// The BFF has already checked who you are. We check for ourselves, because we're the ones who decide.
// Who issues the tokens comes from the AppHost, and who they're for is in appsettings.json.
builder.Services.AddAuthentication().AddJwtBearer();
builder.Services.AddAuthorization();
builder.Services.AddWolverineHttp();

var app = builder.Build();
app.MapDefaultEndpoints();
// Takes messages from anyone who can reach it, so it's only here when there's a CritterWatch.
if (critterWatch["AskMe"] is not null) app.MapWolverineHttpTransportEndpoints();
app.MapWolverineEndpoints();

return await app.RunJasperFxCommands(args);
