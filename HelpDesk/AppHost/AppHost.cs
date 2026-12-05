using JasperFx.Aspire;

// The help desk, by itself. All it knows about the Software Center is contracts/help-desk.md.
var builder = DistributedApplication.CreateBuilder(args);

var nats = builder.AddNats("nats")
    .WithImageTag(StandIns.Nats)
    .WithBindMount("../nats-data/nats.conf", "/etc/nats/nats.conf", true)
    .WithArgs("-c", "/etc/nats/nats.conf")
    .WithJetStream()
    .WithSoftwareCenterStandIn(); // the buttons, in SoftwareCenter.cs

// Makes the streams, and stops. Making one that's already there, the same, does nothing.
// WHY SOFTWARE-CENTER-TITLES is here, when it's theirs: alone, nobody else will make it.
var streams = builder.AddContainer("nats-streams", "natsio/nats-box:0.18.0")
    .WithBindMount("../nats-data/streams", "/streams", isReadOnly: true)
    .WithEnvironment("NATS_URL", nats.Resource.ConnectionStringExpression)
    .WithEntrypoint("/bin/sh")
    .WithArgs("-c", "set -e; for f in /streams/*.json; do nats stream add --config \"$f\"; done")
    .WaitFor(nats);

// WHY no volume: stopping the app starts it again empty, and the titles come back from the stream.
var sql = builder.AddSqlServer("sql")
    .WithImageTag(StandIns.SqlServer);

var issuesDb = sql.AddDatabase("issues-db");

builder.AddDotnetProject("issues", "../Issues/Issues.csproj")
    .WithJasperFxCommands(opts => opts.IncludeMutatingCommands = true)
    .WithReference(issuesDb)
    .WithReference(nats)
    .WithHttpHealthCheck("/health")
    .WaitForCompletion(streams)
    .WaitFor(issuesDb);

builder.Build().Run();
