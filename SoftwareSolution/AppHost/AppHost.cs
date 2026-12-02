using JasperFx.Aspire;

var builder = DistributedApplication.CreateBuilder(args);

var natsTransport = builder.AddNats("nats")
.WithBindMount("../nats-data/nats.conf", "/etc/nats/nats.conf", true)
.WithArgs("-c", "/etc/nats/nats.conf")
.WithTerminal()
.WithJetStream();

var postgres = builder.AddPostgres( "postgres");

var softwareDb = postgres.AddDatabase("software");
var catalogDb = postgres.AddDatabase("catalog-db");
var bffDb = postgres.AddDatabase("bff-db"); // what people asked for; nobody else's business

var identity = builder.AddContainer("identity", "ghcr.io/navikt/mock-oauth2-server:3.0.1")
    .WithHttpEndpoint(9069, 8080)
    .WithBindMount("../MockOauth2/", "/app/resources/software/") // the users and the login page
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
    .WithHttpHealthCheck("/health") // it creates its NATS streams too
    .WaitFor(natsTransport)
    .WaitFor(catalogDb);

var vendors = builder.AddDotnetProject("vendors", "../VendorManagement/VendorManagement.csproj")
.WithJasperFxCommands(opts =>
{
     opts.IncludeMutatingCommands = true; 
})
    .WithReference(softwareDb)
    .WithReference(natsTransport)
    .WithReference(payables.GetEndpoint("http")) // and no WaitFor: vendors can be added without it
    // It creates the NATS streams as it starts, and the BFF can't start without them. So
    // waiting for it has to mean "ready", not just "running".
    .WithHttpHealthCheck("/health")
    .WaitFor(natsTransport)
    .WaitFor(softwareDb)
    .WaitFor(catalog); // it listens to a stream that Catalog makes. Once they're up, either can be down.


var frontend = builder.AddViteApp("frontend", "../frontend", "start");

var bff = builder.AddDotnetProject("bff", "../Bff.Yarp/Bff.Yarp.csproj")
    .WithReference(vendors)
    .WithReference(frontend)
    .WithReference(natsTransport)
    .WithReference(bffDb)
    .WithEnvironment("Authentication__Schemes__OpenIdConnect__Authority", identity.GetEndpoint("http"))
    .WithHttpsEndpoint()
    .WaitFor(bffDb)
    .WaitFor(vendors)
    .WaitFor(catalog);

builder.Build().Run();
