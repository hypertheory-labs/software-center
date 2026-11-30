using System.Security.Claims;
using Bff.Yarp.Endpoints.User.ReadModels;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Bff.Yarp.Endpoints.User.Operations;
public static class UserGet
{
    public static Ok<ReadModels.User> Handle(ClaimsPrincipal principal)
    {
        var user = principal switch
        {
            { Identity.IsAuthenticated: true } => new ReadModels.User
            {
                IsAuthenticated = true,
                Name = principal.FindFirstValue("sub"),
                Claims = principal.Claims.Select(c => new UserClaim { Type = c.Type, Value = c.Value })
            },
            _ => new ReadModels.User
            {
                IsAuthenticated = false,
                Name = null
            }
        };

        return TypedResults.Ok(user);
    }
}