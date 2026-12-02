using Catalog;
using CatalogMessages;
using JasperFx;
using JasperFx.Events.Projections;
using Marten;
using NATS.Client.JetStream.Models;
using Wolverine;
using Wolverine.Marten;
using Wolverine.Nats;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddNpgsqlDataSource("catalog-db");
builder.Services.AddSingleton(TimeProvider.System);
builder.UseWolverine(opts =>
{
    opts.UseNats(builder.Configuration.GetConnectionString("nats") ?? throw new Exception("No connection string for nats"))
        .AutoProvision()
        .UseJetStream(_ => { }); // the streams are in nats-data/streams

    opts.ListenToNatsSubject("catalog.cmd.>").UseJetStream("CATALOG", "catalog-api");

    // Which vendors can be paid, from the first one ever (PayableVendors.cs). Nothing else about them.
    opts.ListenToNatsSubject("vendors.evt.*.payable")
        .UseJetStream("VENDORS", "catalog-payable-vendors")
        .DeliverFrom(ConsumerConfigDeliverPolicy.All);

    opts.PublishMessagesToNatsSubject<CatalogRequestAccepted>(a => $"catalog-requests.evt.{a.RequestId}.accepted");
    opts.PublishMessagesToNatsSubject<CatalogRequestRejected>(r => $"catalog-requests.evt.{r.RequestId}.rejected");
    opts.PublishMessagesToNatsSubject<CatalogItemSummary>(i => $"catalog.evt.{i.Id}.{i.Status.ToString().ToLowerInvariant()}");

    // To VendorManagement, about a removal. Not under catalog.evt, which is for everyone.
    opts.PublishMessagesToNatsSubject<VendorIsClosed>(v => $"catalog.closing.{v.RemovalId}.closed");
    opts.PublishMessagesToNatsSubject<VendorHasItems>(v => $"catalog.closing.{v.RemovalId}.has-items");

    // The item and what we say about it are saved together, then it's said.
    opts.Policies.AutoApplyTransactions();
    opts.Policies.UseDurableOutboxOnAllSendingEndpoints();
    opts.UseRuntimeCompilation();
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

var app = builder.Build();
app.MapDefaultEndpoints();

return await app.RunJasperFxCommands(args);
