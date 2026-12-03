using Bff.Yarp.Endpoints.User.Operations;

namespace Bff.Yarp.Endpoints.User;

public static class BffUserApiExtensions
{
    extension(IEndpointRouteBuilder endpoints)
    {
        internal IEndpointRouteBuilder MapBffUserApi()
        {
            var group = endpoints.MapGroup("/bff").WithTags("BffUser").WithDisplayName("Backend For Frontend User")
                .WithDescription("Endpoints for managing the Backend For Frontend (BFF) user.");

            group.MapGet("/login", GetLogin.Handle)
                .WithName("BffUser_Login")
                .WithSummary("Initiates the login process for the BFF user.")
                .WithDescription("Initiates the login process for the BFF user.");

            group.MapPost("/logout", PostLogout.Handle)
                .WithName("BffUser_Logout")
                .WithSummary("Initiates the logout process for the BFF user.")
                .WithDescription("Initiates the logout process for the BFF user.");

            // Data, so it's under /api. /bff/login and /bff/logout are places the browser goes.
            endpoints.MapGet("/api/user", UserGet.Handle)
                .WithTags("BffUser")
                .WithName("BffUser_Get")
                .WithSummary("Who's signed in, and their claims (roles included).")
                .WithDescription("Always 200: if nobody is signed in, isAuthenticated is false.")
                .AllowAnonymous();

            return endpoints;
        }
    }
}