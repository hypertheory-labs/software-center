using JasperFx.Aspire;

var builder = DistributedApplication.CreateBuilder(args);

var natsTransport = builder.AddNats("nats")
.WithImageTag(StandIns.Nats)
.WithBindMount("../nats-data/nats.conf", "/etc/nats/nats.conf", true)
.WithArgs("-c", "/etc/nats/nats.conf")
.WithTerminal()
.WithJetStream();

// Makes the streams, and stops. They're shared, like the databases: if a service made them, whoever listens to
// that service would have to wait for it. Making one that's already there, the same, does nothing.
var streams = builder.AddContainer("nats-streams", "natsio/nats-box:0.18.0")
    .WithBindMount("../nats-data/streams", "/streams", isReadOnly: true)
    .WithEnvironment("NATS_URL", natsTransport.Resource.ConnectionStringExpression)
    .WithEntrypoint("/bin/sh")
    .WithArgs("-c", "set -e; for f in /streams/*.json; do nats stream add --config \"$f\"; done")
    .WaitFor(natsTransport);

var postgres = builder.AddPostgres("postgres").WithImageTag(StandIns.Postgres);

var softwareDb = postgres.AddDatabase("software");
var catalogDb = postgres.AddDatabase("catalog-db");
var peopleDb = postgres.AddDatabase("people-db");
var bffDb = postgres.AddDatabase("bff-db"); // what people asked for; nobody else's business
var bridgeDb = postgres.AddDatabase("help-desk-bridge-db");

var identity = builder.AddContainer("identity", "ghcr.io/navikt/mock-oauth2-server:7.0.2")
    .WithHttpEndpoint(9069, 8080)
    .WithBindMount("../MockOauth2/", "/app/resources/software/") // the login page, and who its tokens are for
    .WithEnvironment("JSON_CONFIG_PATH", "/app/resources/software/settings/config.json")
    .WithLifetime(ContainerLifetime.Persistent);

// Another team's API, faked: what it says is in AccountsPayable/mappings.
var payables = builder.AddContainer("accounts-payable", "wiremock/wiremock:3.13.1")
    .WithHttpEndpoint(targetPort: 8080)
    .WithBindMount("../AccountsPayable/mappings", "/home/wiremock/mappings", isReadOnly: true);

var catalog = builder.AddDotnetProject("catalog", "../Catalog/Catalog.csproj")
    .WithJasperFxCommands(opts => opts.IncludeMutatingCommands = true)
    .WithReference(catalogDb)
    .WithReference(natsTransport)
    .WithHttpHealthCheck("/health")
    .WaitForCompletion(streams)
    .WaitFor(catalogDb);

var vendors = builder.AddDotnetProject("vendors", "../VendorManagement/VendorManagement.csproj")
.WithJasperFxCommands(opts =>
{
     opts.IncludeMutatingCommands = true; 
})
    .WithReference(softwareDb)
    .WithReference(natsTransport)
    .WithReference(payables.GetEndpoint("http")) // and no WaitFor: vendors can be added without it
    .WithEnvironment("Authentication__Schemes__Bearer__Authority", ReferenceExpression.Create($"{identity.GetEndpoint("http")}/software"))
    .WithHttpHealthCheck("/health")
    .WaitForCompletion(streams)
    .WaitFor(softwareDb);

// Who's who, and what they can do. The setting is the sub of whoever is the first admin.
var people = builder.AddDotnetProject("people", "../People/People.csproj")
    .WithJasperFxCommands(opts => opts.IncludeMutatingCommands = true)
    .WithReference(peopleDb)
    .WithReference(natsTransport)
    .WithEnvironment("Authentication__Schemes__Bearer__Authority", ReferenceExpression.Create($"{identity.GetEndpoint("http")}/software"))
    .WithEnvironment("FirstAdmin", "admin")
    .WithHttpHealthCheck("/health")
    .WaitForCompletion(streams)
    .WaitFor(peopleDb);

var frontend = builder.AddViteApp("frontend", "../frontend", "start");

var bff = builder.AddDotnetProject("bff", "../Bff.Yarp/Bff.Yarp.csproj")
    .WithReference(vendors)
    .WithReference(people)
    .WithReference(frontend)
    .WithReference(natsTransport)
    .WithReference(bffDb)
    .WithEnvironment("Authentication__Schemes__OpenIdConnect__Authority", identity.GetEndpoint("http"))
    .WithHttpsEndpoint()
    .WaitForCompletion(streams) // and not the other services: what it asks them waits until they're there
    .WaitFor(bffDb)
    .WithDemoPeople()
    .WithDemoData();

// What software there is, for the help desk, which is another team's (.norn/published/titles.md). It only listens and tells.
var bridge = builder.AddDotnetProject("help-desk-bridge", "../HelpDeskBridge/HelpDeskBridge.csproj")
    .WithJasperFxCommands(opts => opts.IncludeMutatingCommands = true)
    .WithReference(bridgeDb)
    .WithReference(natsTransport)
    .WithHttpHealthCheck("/health")
    .WaitForCompletion(streams)
    .WaitFor(bridgeDb);

// How long do people wait for a manager? It only listens. WHY it waits for nothing, and nothing waits for it: it's an idea, and may not stay.
builder.AddDotnetProject("waiting", "../Waiting/Waiting.csproj")
    .WithReference(natsTransport)
    .WithUrlForEndpoint("http", url => url.DisplayText = "How long do people wait?");

// Watches the others: what's running, what's being sent, and what failed. WHY nobody waits for it: they don't need it.
var critterWatchDb = postgres.AddDatabase("critterwatch-db");
var critterWatch = builder.AddDotnetProject("critterwatch", "../CritterWatchConsole/CritterWatchConsole.csproj")
    .WithReference(critterWatchDb, connectionName: "critterwatch")
    .WithHttpEndpoint(port: 8001)
    .WithUrlForEndpoint("http", url => url.DisplayText = "Open CritterWatch")
    .WithHttpHealthCheck("/health/live")
    .WaitFor(critterWatchDb);

// The services can be asked things at their ordinary address. The BFF's is open to the world, so it has another for this.
bff.WithHttpEndpoint(name: "critterwatch")
    .WithUrlForEndpoint("critterwatch", url => url.DisplayLocation = UrlDisplayLocation.DetailsOnly) // nothing to see there
    .WithEnvironment("CritterWatch__Port", bff.GetEndpoint("critterwatch").Property(EndpointProperty.TargetPort));
Watch(vendors, "http");
Watch(catalog, "http");
Watch(people, "http");
Watch(bridge, "http");
Watch(bff, "critterwatch");

builder.Build().Run();

void Watch<T>(IResourceBuilder<T> service, string endpoint) where T : IResourceWithEnvironment, IResourceWithEndpoints => service
    .WithEnvironment("CritterWatch__Console", $"{critterWatch.GetEndpoint("http")}/_wolverine/batch/critterwatch")
    .WithEnvironment("CritterWatch__AskMe", $"{service.GetEndpoint(endpoint)}/_wolverine/batch/critterwatch-control");
