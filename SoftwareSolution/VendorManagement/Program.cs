using JasperFx;
using Marten;
using Wolverine;
using Wolverine.Marten;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddNpgsqlDataSource("software");
builder.Services.AddNpgsqlDataSource("Host=localhost;Port=5432;Database=software;Username=postgres;Password=postgres");
builder.UseWolverine(opts =>
{
    



    // Add the auto transaction middleware attachment policy
    opts.Policies.AutoApplyTransactions();
    opts.UseRuntimeCompilation();
});

builder.Services.AddMarten(opts =>
    {

    }).UseNpgsqlDataSource()
    .UseLightweightSessions()
    .IntegrateWithWolverine();

var app = builder.Build();
app.MapDefaultEndpoints();

return await app.RunJasperFxCommands(args);
