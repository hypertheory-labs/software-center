using Bff.Yarp.Endpoints.User;
using Bff.Yarp.Extensions;
using Bff.Yarp.Intents;
using Duende.AccessTokenManagement.OpenIdConnect;
using JasperFx.Events.Projections;
using Marten;
using VendorMessages;
using Wolverine;
using Wolverine.Http;
using Wolverine.Marten;
using Wolverine.Nats;

var builder = WebApplication.CreateBuilder(args);
builder.AddNpgsqlDataSource("bff-db");
builder.Services.AddSingleton(TimeProvider.System);
builder.Host.UseWolverine(opts =>
{
    opts.UseRuntimeCompilation();
    opts.UseNats(builder.Configuration.GetConnectionString("nats") ??
                 throw new Exception("No connection string for nats"))
        .AutoProvision()
        .UseJetStream(js =>
        {

        });

    opts.PublishMessage<CreateVendor>().ToNatsSubject("vendors.cmd.create");

    // Answers to what we asked for (Intents/).
    opts.ListenToNatsSubject("vendor-requests.evt.>")
        .UseJetStream("VENDOR-REQUESTS", "bff-api")
        .ProcessInline();

    // An intent and the command it sends are saved together, then the command is sent.
    opts.Policies.AutoApplyTransactions();
    opts.Policies.UseDurableOutboxOnAllSendingEndpoints();
});
builder.Services.AddMarten(opts =>
    {
        opts.Projections.Snapshot<Intent>(SnapshotLifecycle.Inline);
        opts.Schema.For<Intent>().Index(i => i.UserId); // "everything Mary asked for"
    }).UseNpgsqlDataSource()
    .UseLightweightSessions()
    .IntegrateWithWolverine();
builder.Services.AddWolverineHttp();

builder.AddServiceDefaults();
builder.AddBffYarpReverseProxy();
builder.AddAuthenticationSchemes();
builder.Services.AddPolicies();
builder.Services.AddOpenIdConnectAccessTokenManagement();
builder.Services.AddProblemDetails();
var app = builder.Build();
app.MapDefaultEndpoints();
app.MapReverseProxy();
app.MapBffUserApi();
app.MapWolverineEndpoints();
app.UseAuthentication();
app.UseAuthorization();
app.UseStatusCodePages();
app.UseExceptionHandler();

app.Run();
