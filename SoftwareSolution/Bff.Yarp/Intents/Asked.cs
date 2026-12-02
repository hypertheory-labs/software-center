using System.Security.Claims;
using System.Text.Json;
using Bff.Yarp.Extensions;
using Marten;
using Microsoft.AspNetCore.Mvc;

namespace Bff.Yarp.Intents;

/// <summary>What every kind of intent does first: is this new, or have they asked it before?</summary>
/// <param name="Answer">If it isn't new (or has no usable key), what to say. Nothing else should happen.</param>
public record Asked(Guid Id, Guid UserId, string Json, IResult? Answer)
{
    public static async Task<Asked> Check<T>(
        string? key, string kind, T ask, ClaimsPrincipal user, IQuerySession session, CancellationToken cancellation)
    {
        var userId = user.Id();
        var json = JsonSerializer.Serialize(ask, JsonSerializerOptions.Web);
        if (!Guid.TryParse(key, out var id) || id == Guid.Empty)
            return new Asked(id, userId, json,
                Results.Problem("This request needs an Idempotency-Key header, with a UUID in it.", statusCode: 400));

        var earlier = await session.LoadAsync<Intent>(id, cancellation);
        return new Asked(id, userId, json, earlier switch
        {
            null => null,
            _ when earlier.UserId == userId && earlier.Kind == kind && earlier.Ask == json => Results.Ok(IntentView.Of(earlier)),
            _ => Results.Problem("Something else was already asked for with this Idempotency-Key.", statusCode: 422),
        });
    }

    /// <summary>Two copies at the same instant: Check found nothing for either, and this one lost.</summary>
    /// <remarks>
    /// Sending it again gets the 200. (409 for this and 422 for a reused key is what Wolverine's
    /// [DeduplicatedWithResponse] does. We don't need that: it would repeat the first response,
    /// "pending", and the intent can say what's happened since.)
    /// </remarks>
    public static ProblemDetails AtTheSameInstant => new()
    {
        Status = 409,
        Detail = "This is already being handled. Send it again to see how it's going.",
    };

    public static IResult Invalid(string field, string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });
}
