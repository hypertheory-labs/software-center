using Wolverine.Http.Transport;

namespace Bff.Yarp.Extensions;

public static class CritterWatchPort
{
    private const string Routes = "/_wolverine";

    /// <summary>Lets CritterWatch ask us things, on a port of its own.</summary>
    /// <remarks>
    /// WHY a port: these routes take messages from anyone, signed in or not, and messages are how everything here is
    /// decided. So they aren't on the port that's open to the world, and nothing else is on this one.
    /// </remarks>
    public static void MapForCritterWatch(this WebApplication app, int port)
    {
        app.Use((context, next) =>
        {
            var theirPort = context.Connection.LocalPort == port;
            var theirRoute = context.Request.Path.StartsWithSegments(Routes);
            if (theirPort == theirRoute) return next(context);

            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        });
        app.MapWolverineHttpTransportEndpoints();
    }
}
