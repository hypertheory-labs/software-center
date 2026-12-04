using Waiting;

// How long do people wait for a manager? Somebody wondered, and this finds out. It only listens, so nobody has to know it's
// here, and if nobody looks at it, delete it.
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<Announcements>();
builder.Services.AddHostedService(services => services.GetRequiredService<Announcements>());
var app = builder.Build();

app.MapGet("/", (Announcements announcements) => announcements.Waits is { } waits
    ? Results.Text(waits.InWords(DateTimeOffset.UtcNow))
    : Results.Text("We can't hear the catalog, so we don't know. Try again in a moment.", statusCode: 503));

app.Run();

public partial class Program;
