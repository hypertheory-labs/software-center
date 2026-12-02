#:package Aspire.Hosting.AppHost@17.0.0
#:package Aspire.Hosting.Dotnet@17.0.0
#:package Aspire.Hosting.PostgreSQL@17.0.0
#:package JasperFx.Aspire@3.19.1
#:package Aspire.Hosting.Javascript@17.0.0
#:package Aspire.Hosting.Nats@17

using JasperFx.Aspire;

var builder = DistributedApplication.CreateBuilder(args);

var natsTransport = builder.AddNats("nats")
.WithBindMount("./nats-data/nats.conf", "/etc/nats/nats.conf", true)
.WithArgs("-c", "/etc/nats/nats.conf")
.WithTerminal()
.WithJetStream();

var postgres = builder.AddPostgres( "postgres");

var softwareDb = postgres.AddDatabase("software");
var bffDb = postgres.AddDatabase("bff-db"); // what people asked for; nobody else's business

var identity = builder.AddContainer("identity", "ghcr.io/navikt/mock-oauth2-server:3.0.1")
    .WithHttpEndpoint(9069, 8080)
    .WithBindMount("./MockOauth2/", "/app/resources/software/") // the users and the login page
    .WithEnvironment("JSON_CONFIG_PATH", "/app/resources/software/settings/config.json")
    .WithLifetime(ContainerLifetime.Persistent);

var vendors = builder.AddDotnetProject("vendors", "VendorManagement/VendorManagement.csproj")
.WithJasperFxCommands(opts =>
{
     opts.IncludeMutatingCommands = true; 
})
    .WithReference(softwareDb)
    .WithReference(natsTransport)
    .WaitFor(softwareDb);


var frontend = builder.AddViteApp("frontend", "frontend", "start");

var bff = builder.AddDotnetProject("bff", "Bff.Yarp/Bff.Yarp.csproj")
    .WithReference(vendors)
    .WithReference(frontend)
    .WithReference(natsTransport)
    .WithReference(bffDb)
    .WithEnvironment("Authentication__Schemes__OpenIdConnect__Authority", identity.GetEndpoint("http"))
    .WithHttpsEndpoint()
    .WaitFor(bffDb)
    .WaitFor(vendors);

builder.Build().Run();