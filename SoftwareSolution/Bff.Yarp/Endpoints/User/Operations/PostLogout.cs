using System.Security.Claims;
using Bff.Yarp.Extensions;
using Bff.Yarp.Streaming;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Bff.Yarp.Endpoints.User.Operations;

public static class PostLogout
{
    // WHY no antiforgery token: the cookie is SameSite=Strict, so a form on another site arrives
    // without it, and to us that's someone who isn't signed in.
    // WHY not a 401 for them: the browser is coming here as a page, and it would be a blank one.
    public static Results<SignOutHttpResult, RedirectHttpResult> Handle(ClaimsPrincipal user, BrowserStreams streams)
    {
        if (user.Identity is not { IsAuthenticated: true }) return TypedResults.LocalRedirect("/");

        streams.End(user.Id());
        return TypedResults.SignOut(new AuthenticationProperties { RedirectUri = "/" },
            [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme]);
    }
}
