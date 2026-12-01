using JasperFx;
using JasperFx.Events.Projections;
using Marten;
using VendorManagement;
using Wolverine;
using Wolverine.Marten;
using Wolverine.Nats;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddNpgsqlDataSource("software");
builder.Services.AddNpgsqlDataSource("Host=localhost;Port=5432;Database=software;Username=postgres;Password=postgres");
builder.UseWolverine(opts =>
{

    

    opts.UseNats(builder.Configuration.GetConnectionString("nats") ??
                 throw new Exception("No connection string found"));


    opts.ListenToNatsSubject("vendors.>")
        .UseJetStream("VENDORS", "vendor-api");


    // Add the auto transaction middleware attachment policy
    opts.Policies.AutoApplyTransactions();
    opts.UseRuntimeCompilation();
});

builder.Services.AddMarten(opts =>
    {
        opts.Projections.Snapshot<Vendor>(SnapshotLifecycle.Inline);

    }).UseNpgsqlDataSource()
    .UseLightweightSessions()
    .IntegrateWithWolverine();

var app = builder.Build();
app.MapDefaultEndpoints();

return await app.RunJasperFxCommands(args);
