#:package Aspire.Hosting.AppHost@17.0.0
#:package Aspire.Hosting.Dotnet@17.0.0
#:package Aspire.Hosting.PostgreSQL@17.0.0
#:package JasperFx.Aspire@3.19.1
#:package Aspire.Hosting.Javascript@17.0.0

using JasperFx.Aspire;

var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres( "postgres");

var softwareDb = postgres.AddDatabase("software");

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
    .WaitFor(softwareDb);


var frontend = builder.AddViteApp("frontend", "frontend", "start");

var bff = builder.AddDotnetProject("bff", "Bff.Yarp/Bff.Yarp.csproj")
    .WithReference(vendors)
    .WithReference(frontend)
    .WithEnvironment("Authentication__Schemes__OpenIdConnect__Authority", identity.GetEndpoint("http"))
    .WithHttpsEndpoint()
    .WaitFor(vendors);

builder.Build().Run();