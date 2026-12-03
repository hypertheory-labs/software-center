using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;

namespace Bff.Yarp.Extensions;

/// <summary>Tells the browser what may be in our page, so it can refuse anything else.</summary>
/// <remarks>
/// WHY no nonce: that's for scripts and styles written into the page, and all of ours are files. An Angular component with
/// `styles` of its own would change that, because Angular writes them into the page.
/// </remarks>
public class PageHeaders(RequestDelegate next, IOptionsMonitor<OpenIdConnectOptions> signIn)
{
    private readonly string _policy = string.Join("; ",
        "default-src 'self'",
        "img-src 'self' data:", // daisyUI has a picture written into its stylesheet
        "base-uri 'self'",
        // Signing out is a form that comes to us and is sent on to the identity provider, and the browser checks both.
        $"form-action 'self' {AddressOf(signIn.Get(OpenIdConnectDefaults.AuthenticationScheme))}",
        "frame-ancestors 'none'");

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.Headers.ContentSecurityPolicy = _policy;
        context.Response.Headers.XContentTypeOptions = "nosniff"; // if it isn't a script, it can't be used as one
        return next(context);
    }

    private static string AddressOf(OpenIdConnectOptions options) =>
        new Uri(options.Authority!).GetLeftPart(UriPartial.Authority);
}
