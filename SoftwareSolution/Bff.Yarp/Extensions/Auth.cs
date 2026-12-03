using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Bff.Yarp.Extensions;

public static class AuthExtensions
{
    extension(IHostApplicationBuilder builder)
    {
        public IHostApplicationBuilder AddAuthenticationSchemes()
        {
            builder.Services.AddAuthentication(options =>
                {
                    options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                    // WHY not OpenIdConnect: that redirects to a login page, which a fetch can't
                    // follow. The cookie answers 401 (below), and /bff/login is how to sign in.
                    options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                })
                .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
                {
                    // "__Host-" is a rule browsers keep: only this exact host can set it, and only over https.
                    options.Cookie.Name = "__Host-SoftwareCenter";
                    options.Cookie.SameSite = SameSiteMode.Strict;
                    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                    options.Events.OnRedirectToLogin = context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        return Task.CompletedTask;
                    };
                    options.Events.OnRedirectToAccessDenied = context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status403Forbidden;
                        return Task.CompletedTask;
                    };
                })
                .AddOpenIdConnect(OpenIdConnectDefaults.AuthenticationScheme, options =>
                {
                    // options.SaveTokens = true;
                    options.MapInboundClaims = false;

                    options.MetadataAddress = options.Authority + "/software/.well-known/openid-configuration";
                    options.ResponseMode = OpenIdConnectResponseMode.FormPost;
                    options.ResponseType = OpenIdConnectResponseType.Code;
                });

            return builder;
        }
    }
}
