using JasperFx;
using JasperFx.CodeGeneration;
using Bff.Yarp.Endpoints.User;
using Bff.Yarp.Extensions;
using Bff.Yarp.Catalog;
using Bff.Yarp.Intents;
using Bff.Yarp.People;
using Bff.Yarp.Streaming;
using Bff.Yarp.Vendors;
using Duende.AccessTokenManagement;
using Duende.AccessTokenManagement.OpenIdConnect;
using JasperFx.Events.Projections;
using Marten;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using NATS.Client.JetStream.Models;
using CatalogMessages;
using PeopleMessages;
using VendorMessages;
using Wolverine;
using Wolverine.CritterWatch;
using Wolverine.Http;
using Wolverine.Http.Transport;
using Wolverine.Marten;
using Wolverine.Nats;

var builder = WebApplication.CreateBuilder(args);
builder.AddNpgsqlDataSource("bff-db");
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(new AnswerPatience(
    builder.Configuration.GetValue("AnswerPatience", TimeSpan.FromMinutes(2))));
builder.Services.CritterStackDefaults(critters =>
{
    critters.Development.GeneratedCodeMode = TypeLoadMode.Dynamic;
    critters.Production.GeneratedCodeMode = TypeLoadMode.Static; // written ahead, by build-release.sh
    critters.Production.AssertAllPreGeneratedTypesExist = true; // and if it wasn't, don't start
});
var critterWatch = builder.Configuration.GetSection("CritterWatch");
builder.Host.UseWolverine(opts =>
{
    // Otherwise it guesses, and under test it can guess the test project and find no handlers.
    opts.ApplicationAssembly = typeof(Intent).Assembly;
    // Wolverine 7 would put the signed-in name on every message we send, and in Marten. Who asked is in the message,
    // and nothing checks a header (guides/passing-on-who-you-are.md).
    opts.EnableRelayOfUserName = false;

    opts.UseNats(builder.Configuration.GetConnectionString("nats") ??
                 throw new Exception("No connection string for nats"))
        .AutoProvision()
        .UseJetStream(js =>
        {

        });

    // CritterWatch, if the AppHost says where it is: what we tell it, and where it can ask us things.
    if (critterWatch["Console"] is { } console)
    {
        opts.UseHttpTransport();
        opts.AddCritterWatchMonitoring(new Uri(console), new Uri(critterWatch["AskMe"]!));
    }

    opts.PublishMessage<CreateVendor>().ToNatsSubject("vendors.cmd.create").UseJetStream("VENDOR-COMMANDS");
    opts.PublishMessage<RemoveVendor>().ToNatsSubject("vendors.cmd.remove").UseJetStream("VENDOR-COMMANDS");
    opts.PublishMessage<ChangeContact>().ToNatsSubject("vendors.cmd.change-contact").UseJetStream("VENDOR-COMMANDS");
    opts.PublishMessage<ProposeItem>().ToNatsSubject("catalog.cmd.propose").UseJetStream("CATALOG-COMMANDS");
    opts.PublishMessage<ReviewItem>().ToNatsSubject("catalog.cmd.review").UseJetStream("CATALOG-COMMANDS");
    opts.PublishMessage<RetireItem>().ToNatsSubject("catalog.cmd.retire").UseJetStream("CATALOG-COMMANDS");
    opts.PublishMessage<ChangeRole>().ToNatsSubject("people.cmd.change-role").UseJetStream("PEOPLE-COMMANDS");
    opts.PublishMessage<PersonTurnedUp>().ToNatsSubject("people-arrivals.turned-up").UseJetStream("PEOPLE-ARRIVALS");

    // Answers to what we asked for (Intents/).
    opts.ListenToNatsSubject("vendor-requests.evt.>")
        .UseJetStream("VENDOR-REQUESTS", "bff-api")
        .ProcessInline();
    opts.ListenToNatsSubject("catalog-requests.evt.>")
        .UseJetStream("CATALOG-REQUESTS", "bff-api")
        .ProcessInline();
    opts.ListenToNatsSubject("people-requests.evt.>")
        .UseJetStream("PEOPLE-REQUESTS", "bff-api")
        .ProcessInline();

    // Vendors that are new or gone, whoever asked (Vendors/). From the first one ever, so a BFF with
    // an empty database builds the whole list.
    // FOR REAL: that works while NATS remembers our place and we remember the list. Lose only
    // the database, and this consumer has to be deleted too, or it carries on where it was.
    opts.ListenToNatsSubject("vendors.evt.>")
        .UseJetStream("VENDORS", "bff-vendor-list")
        .DeliverFrom(ConsumerConfigDeliverPolicy.All)
        .ProcessInline();

    // The catalog, the same way (Catalog/).
    opts.ListenToNatsSubject("catalog.evt.>")
        .UseJetStream("CATALOG", "bff-catalog")
        .DeliverFrom(ConsumerConfigDeliverPolicy.All)
        .ProcessInline();

    // What everyone can do, the same way (People/).
    opts.ListenToNatsSubject("people.evt.>")
        .UseJetStream("PEOPLE", "bff-roles")
        .DeliverFrom(ConsumerConfigDeliverPolicy.All)
        .ProcessInline();

    // A reminder to see if we got one (Intents/Unanswered.cs). In the database, so a restart doesn't forget it.
    opts.LocalQueueFor<StillWaiting>().UseDurableInbox();

    // An intent and the command it sends are saved together, then the command is sent.
    opts.Policies.AutoApplyTransactions();
    // (Only for JetStream, so every Publish above says which stream. Without that there's no outbox, and nothing says so.)
    opts.Policies.UseDurableOutboxOnAllSendingEndpoints();
});
builder.Services.AddMarten(opts =>
    {
        opts.Projections.Snapshot<Intent>(SnapshotLifecycle.Inline);
        opts.Projections.Snapshot<VendorList>(SnapshotLifecycle.Inline);
        opts.Schema.For<ListedItem>().UseNumericRevisions(true).Index(i => i.Status);
        opts.Schema.For<PersonRole>().UseNumericRevisions(true);
        opts.Schema.For<Intent>().Index(i => i.UserId); // "everything Mary asked for"
    }).UseNpgsqlDataSource()
    .UseLightweightSessions()
    .IntegrateWithWolverine();
builder.Services.AddWolverineHttp();
builder.Services.AddSingleton<BrowserStreams>();

builder.AddServiceDefaults();
builder.AddBffYarpReverseProxy();
builder.AddAuthenticationSchemes();
builder.Services.AddPolicies();
builder.Services.AddScoped<IClaimsTransformation, RoleFromOurCopy>();
// It renews a token with whichever scheme challenges by default, and ours is the cookie (Auth.cs), which can't.
builder.Services.AddOpenIdConnectAccessTokenManagement(options =>
    options.ChallengeScheme = Scheme.Parse(OpenIdConnectDefaults.AuthenticationScheme));
builder.Services.AddProblemDetails();
var app = builder.Build();
app.UseMiddleware<PageHeaders>();
if (critterWatch.GetValue<int?>("Port") is { } port) app.MapForCritterWatch(port);
app.MapDefaultEndpoints();
app.MapReverseProxy();
app.MapBffUserApi();
app.MapWolverineEndpoints();
app.MapBrowserEvents();
app.UseAuthentication();
app.UseAuthorization();
app.UseStatusCodePages();
app.UseExceptionHandler();

return await app.RunJasperFxCommands(args);
