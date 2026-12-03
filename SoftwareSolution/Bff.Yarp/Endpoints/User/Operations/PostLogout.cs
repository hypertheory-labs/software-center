using System.Security.Claims;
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
    public static Results<SignOutHttpResult, RedirectHttpResult> Handle(ClaimsPrincipal user) =>
        user.Identity is { IsAuthenticated: true }
            ? TypedResults.SignOut(new AuthenticationProperties { RedirectUri = "/" },
                [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme])
            : TypedResults.LocalRedirect("/");
}
