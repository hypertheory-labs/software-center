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
builder.UseWolverine(opts =>
{
    
    opts.UseNats(builder.Configuration.GetConnectionString("nats") ??
                 throw new Exception("No connection string found"));
    
    opts.ListenToNatsSubject("vendors.>")
        .UseJetStream("VENDORS", "vendor-api");
    
    opts.PublishMessagesToNatsSubject<VendorCreateAccepted>((v) => $"vendor-requests.evt.{v.RequestId}.accepted");
    opts.PublishMessagesToNatsSubject<VendorCreateRejected>((v) => $"vendor-requests.evt.{v.RequestId}.rejected");
    opts.PublishMessagesToNatsSubject<Vendor>((v) => $"vendor.evt.{v.Id}.created");
    opts.Policies.AutoApplyTransactions();
    opts.UseRuntimeCompilation();
});

builder.Services.AddMarten(opts =>
    {
        opts.Schema.For<Vendor>();

    }).UseNpgsqlDataSource()
    .UseLightweightSessions()
    .IntegrateWithWolverine();

var app = builder.Build();
app.MapDefaultEndpoints();

return await app.RunJasperFxCommands(args);
