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
    // without it. One on a neighbour (other.company.com is the same site) does bring it, but all it
    // can do here is sign you out. Anything that matters needs a header, which a form can't send.
    // WHY not a 401 without the cookie: the browser is coming here as a page, and it would be a blank one.
    public static Results<SignOutHttpResult, RedirectHttpResult> Handle(ClaimsPrincipal user, BrowserStreams streams)
    {
        if (user.Identity is not { IsAuthenticated: true }) return TypedResults.LocalRedirect("/");

        streams.End(user.Id());
        return TypedResults.SignOut(new AuthenticationProperties { RedirectUri = "/" },
            [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme]);
    }
}
