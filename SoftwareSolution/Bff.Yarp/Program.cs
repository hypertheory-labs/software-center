using  Bff.Yarp.Extensions;
using Duende.AccessTokenManagement.OpenIdConnect;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddBffYarpReverseProxy();
builder.AddAuthenticationSchemes();
builder.Services.AddOpenIdConnectAccessTokenManagement();
builder.Services.AddProblemDetails();
var app = builder.Build();

app.MapDefaultEndpoints();
app.MapReverseProxy();

app.UseAuthentication();
app.UseAuthorization();
app.UseStatusCodePages();
app.UseExceptionHandler();

app.Run();