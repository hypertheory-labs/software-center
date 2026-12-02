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
builder.UseWolverine(opts =>
{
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

    opts.PublishMessagesToNatsSubject<VendorCreateAccepted>(v => $"vendor-requests.evt.{v.RequestId}.accepted");
    opts.PublishMessagesToNatsSubject<VendorCreateRejected>(v => $"vendor-requests.evt.{v.RequestId}.rejected");
    opts.PublishMessagesToNatsSubject<VendorSummary>(v => $"vendors.evt.{v.Id}.created");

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
    }).UseNpgsqlDataSource()
    .UseLightweightSessions()
    .IntegrateWithWolverine();

var app = builder.Build();
app.MapDefaultEndpoints();

return await app.RunJasperFxCommands(args);
