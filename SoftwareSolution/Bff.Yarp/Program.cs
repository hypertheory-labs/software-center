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
        .AutoProvision()
        .UseJetStream(js =>
        {

        });
    
    opts.PublishMessage<CreateVendor>().ToNatsSubject("vendors.cmd.create");
    
    opts.ListenToNatsSubject("vendor-requests.evt.>")
        .UseJetStream("VENDOR-REQUESTS", "bff-api")
        .ProcessInline();
   
    opts.ListenToNatsSubject("vendors.evt.>")
        .UseJetStream("VENDORS", "bff-api")
        .ProcessInline();
    
    opts.ListenToNatsSubject("vendors.cmd.>")
        .UseJetStream("VENDORS", "bff-api")
        .ProcessInline();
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

public static class ThingHandler
{
    public static void Handle(VendorCreateRejected message, ILogger logger)
    {
        logger.LogInformation("Got a rejected message for vendor {VendorId} with reason {Reason}", message.RequestId, message.Reason);
    }

    public static void Handle(VendorCreateAccepted message, ILogger logger)
    {
        logger.LogInformation("Got an accepted message for vendor {VendorId}", message.RequestId);
    }

    public static void Handle(VendorSummary vendor, ILogger logger)
    {
        logger.LogInformation("Got a vendor {VendorId} with name {Name} and url {Url}", vendor.Id, vendor.Name, vendor.Url);
    }
}