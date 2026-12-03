using Bff.Yarp.Extensions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Bff.Yarp.Endpoints.User.Operations;

public static class GetLogin
{
    public static ChallengeHttpResult Handle(string? returnUrl, HttpContext context) =>
        TypedResults.Challenge(
            new AuthenticationProperties { RedirectUri = context.BuildRedirectUrl(returnUrl) },
            [OpenIdConnectDefaults.AuthenticationScheme]);
}
