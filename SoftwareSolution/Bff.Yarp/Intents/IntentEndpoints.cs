using System.Security.Claims;
using System.Text.Json;
using Bff.Yarp.Extensions;
using Bff.Yarp.Streaming;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace Bff.Yarp.Intents;

/// <summary>An intent as the person who asked sees it.</summary>
public record IntentView(
    Guid Id, string Kind, JsonElement Ask, string Status, string? Reason, Guid? Made, Guid? Existing,
    DateTimeOffset RequestedAt, DateTimeOffset? DecidedAt)
{
    public static IntentView Of(Intent i) => new(
        i.Id, i.Kind, JsonDocument.Parse(i.Ask).RootElement, i.Status.ToString().ToLowerInvariant(), i.Reason, i.Made,
        i.Existing, i.RequestedAt, i.DecidedAt);

    /// <summary>Tells the person who asked. A decided intent never changes, so this is all of it.</summary>
    public static BrowserEvent Decided(Intent i) => BrowserEvent.For(i.UserId, "intent-decided", Of(i));
}

/// <summary>
/// Reading intents, whatever kind they are. Each kind has its own POST, beside its rules
/// (AddVendor.cs).
/// </summary>
[Authorize]
public static class IntentEndpoints
{
    [WolverineGet("/api/intents/{id}")]
    public static async Task<IResult> Get(Guid id, ClaimsPrincipal user, IQuerySession session, CancellationToken cancellation)
    {
        var intent = await session.LoadAsync<Intent>(id, cancellation);
        // Someone else's is a 404 too: whether it exists is none of their business.
        return intent is null || intent.UserId != user.Id() ? Results.NotFound() : Results.Ok(IntentView.Of(intent));
    }

    /// <summary>Everything the signed-in person has asked for, newest first.</summary>
    /// <remarks>FOR REAL: paging.</remarks>
    [WolverineGet("/api/intents")]
    public static async Task<IReadOnlyList<IntentView>> List(
        ClaimsPrincipal user, IQuerySession session, CancellationToken cancellation)
    {
        var userId = user.Id();
        var mine = await session.Query<Intent>()
            .Where(i => i.UserId == userId)
            .OrderByDescending(i => i.RequestedAt)
            .Take(50)
            .ToListAsync(cancellation);
        return [.. mine.Select(IntentView.Of)];
    }
}
