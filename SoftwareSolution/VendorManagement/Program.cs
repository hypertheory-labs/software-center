using CatalogMessages;
using JasperFx;
using JasperFx.Events.Projections;
using Marten;
using VendorManagement;
using VendorMessages;
using Wolverine;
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
builder.Services.AddHttpClient(nameof(AccountsPayable), http =>
{
    http.BaseAddress = new Uri("http://accounts-payable");
    http.Timeout = TimeSpan.FromSeconds(10);
}).RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
builder.Services.AddSingleton<AccountsPayable>();
builder.UseWolverine(opts =>
{
    // Otherwise it guesses, and under test it can guess the test project and find no handlers.
    opts.ApplicationAssembly = typeof(Vendor).Assembly;

    opts.UseNats(builder.Configuration.GetConnectionString("nats") ??
                 throw new Exception("No connection string found"))
        .AutoProvision()
        .UseJetStream(js =>
        {

        }).DefineStream("VENDORS", stream => stream.WithSubject("vendors.>"))
        .DefineStream("VENDOR-REQUESTS", stream => stream.WithSubject("vendor-requests.>"));

    // Only the commands: vendors.evt.> is what this service says, not what it's asked.
    opts.ListenToNatsSubject("vendors.cmd.>")
        .UseJetStream("VENDORS", "vendor-api");

    // What Catalog says about a vendor we're removing (RemovingVendors.cs).
    opts.ListenToNatsSubject("catalog.closing.>")
        .UseJetStream("CATALOG", "vendor-removals");
    opts.PublishMessage<CloseVendor>().ToNatsSubject("catalog.cmd.close");
    opts.PublishMessage<ReopenVendor>().ToNatsSubject("catalog.cmd.reopen");
    // What we've told ourselves to do later is kept in the database, so a restart doesn't forget it.
    opts.LocalQueueFor<RemovalTookTooLong>().UseDurableInbox();
    opts.LocalQueueFor<OpenPayablesAccount>().UseDurableInbox();
    opts.LocalQueueFor<PayablesAccountIsOpen>().UseDurableInbox();

    opts.PublishMessagesToNatsSubject<VendorCreateAccepted>(v => $"vendor-requests.evt.{v.RequestId}.accepted");
    opts.PublishMessagesToNatsSubject<VendorCreateRejected>(v => $"vendor-requests.evt.{v.RequestId}.rejected");
    opts.PublishMessagesToNatsSubject<VendorSummary>(v => $"vendors.evt.{v.Id}.{(v.CanBePaid ? "payable" : "created")}");
    opts.PublishMessagesToNatsSubject<VendorRemoveAccepted>(v => $"vendor-requests.evt.{v.RequestId}.accepted");
    opts.PublishMessagesToNatsSubject<VendorRemoveRejected>(v => $"vendor-requests.evt.{v.RequestId}.rejected");
    opts.PublishMessagesToNatsSubject<VendorGone>(v => $"vendors.evt.{v.Id}.removed");

    // The vendor and the answer are saved together, then the answer is sent. A crash in
    // between sends it late, not never.
    opts.Policies.AutoApplyTransactions();
    opts.Policies.UseDurableOutboxOnAllSendingEndpoints();
    opts.UseRuntimeCompilation();
});

builder.Services.AddMarten(opts =>
    {
        opts.Projections.Snapshot<Vendor>(SnapshotLifecycle.Inline);

        // "One vendor per domain" spans streams, so it's a consistency boundary over every
        // event tagged with the domain (DCB), not a rule inside one vendor's stream.
        opts.Events.RegisterTagType<WebDomain>("web_domain").ForAggregate<DomainHolder>();
        opts.Events.TagWith<VendorAdded>(e => e.Domain);
        opts.Events.TagWith<VendorRefused>(e => e.Domain);
        opts.Events.TagWith<VendorRemoved>(e => e.Domain);
    }).UseNpgsqlDataSource()
    .UseLightweightSessions()
    .IntegrateWithWolverine();

var app = builder.Build();
app.MapDefaultEndpoints();

return await app.RunJasperFxCommands(args);
