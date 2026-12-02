using Catalog;
using CatalogMessages;
using JasperFx;
using JasperFx.Events.Projections;
using Marten;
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
        .UseJetStream(_ => { })
        .DefineStream("CATALOG", stream => stream.WithSubject("catalog.>"))
        .DefineStream("CATALOG-REQUESTS", stream => stream.WithSubject("catalog-requests.>"));

    opts.ListenToNatsSubject("catalog.cmd.>").UseJetStream("CATALOG", "catalog-api");

    opts.PublishMessagesToNatsSubject<CatalogRequestAccepted>(a => $"catalog-requests.evt.{a.RequestId}.accepted");
    opts.PublishMessagesToNatsSubject<CatalogRequestRejected>(r => $"catalog-requests.evt.{r.RequestId}.rejected");
    opts.PublishMessagesToNatsSubject<CatalogItemSummary>(i => $"catalog.evt.{i.Id}.{i.Status.ToString().ToLowerInvariant()}");

    // The item and what we say about it are saved together, then it's said.
    opts.Policies.AutoApplyTransactions();
    opts.Policies.UseDurableOutboxOnAllSendingEndpoints();
    opts.UseRuntimeCompilation();
});

builder.Services.AddMarten(opts => opts.Projections.Snapshot<CatalogItem>(SnapshotLifecycle.Inline))
    .UseNpgsqlDataSource()
    .UseLightweightSessions()
    .IntegrateWithWolverine();

var app = builder.Build();
app.MapDefaultEndpoints();

return await app.RunJasperFxCommands(args);
