using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using ServiceDefaults;

namespace Bff.Yarp.Streaming;

public static class EventsEndpoint
{
    /// <summary>GET /api/events: what's happening, for whoever is signed in. One stream per tab.</summary>
    /// <remarks>
    /// "subscribed" (look again), "intent-decided" and "intent-changed" (the intent, whole), "vendors-changed"
    /// (the list's new version), "catalog-changed" (which item), "role-changed" (yours), and "heartbeat". They can arrive in any order, and it's all a
    /// convenience: a browser that never opens this can still find out everything by asking.
    /// </remarks>
    public static void MapBrowserEvents(this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("/api/events", (ClaimsPrincipal user, BrowserStreams streams, HttpContext context) =>
                TypedResults.ServerSentEvents(streams.Open(user.Id(), SignedInUntil(context), context.RequestAborted)))
            .RequireAuthorization();

    private static DateTimeOffset? SignedInUntil(HttpContext context) =>
        context.Features.Get<IAuthenticateResultFeature>()?.AuthenticateResult?.Properties?.ExpiresUtc;
}
