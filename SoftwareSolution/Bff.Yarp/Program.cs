using Bff.Yarp.Endpoints.User;
using  Bff.Yarp.Extensions;
using Duende.AccessTokenManagement.OpenIdConnect;
using VendorMessages;
using Wolverine;
using Wolverine.Http;
using Wolverine.Nats;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseWolverine(opts =>
{
    opts.UseRuntimeCompilation();
    opts.UseNats(builder.Configuration.GetConnectionString("nats") ??
                 throw new Exception("No connection string for nats"))
        .UseJetStream(js =>
        {

        }).DefineStream("VENDORS", stream => stream.WithSubject("vendors.>"));
    opts.PublishMessage<CreateVendor>().ToNatsSubject("vendors.add");
    opts.ListenToNatsSubject("vendor-requests.evt.>").ProcessInline();
    opts.ListenToNatsSubject("vendor.evt.>").ProcessInline();
});
builder.Services.AddWolverineHttp();

builder.AddServiceDefaults();
builder.AddBffYarpReverseProxy();
builder.AddAuthenticationSchemes();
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