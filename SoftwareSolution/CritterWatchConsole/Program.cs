using CritterWatch.Services.Hosting;
using Wolverine.Http.Transport;

// The console for Wolverine and Marten: what's running, what's being sent, and what failed. https://critterwatch.jasperfx.net
// It's only for looking, on your own machine. Nothing depends on it, and it has no sign-in.
var builder = WebApplication.CreateBuilder(args);
builder.AddCritterWatch(builder.Configuration.GetConnectionString("critterwatch") ??
                        throw new Exception("No connection string for critterwatch"));

var app = builder.Build();
app.UseCritterWatch();
// Where the services report to. WHY not NATS, like everything else: the console won't start with it
// (https://github.com/hypertheory-labs/software-center/issues/35).
app.MapWolverineHttpTransportEndpoints();
app.Run();
