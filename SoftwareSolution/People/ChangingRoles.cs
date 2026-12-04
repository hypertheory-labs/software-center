using System.Security.Claims;
using JasperFx;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleMessages;
using ServiceDefaults;
using Wolverine;
using Wolverine.Http;

namespace People;

/// <param name="Version">Send this back when you change their role: it says what you were looking at.</param>
public record PersonView(Guid Id, string Name, Role Role, int Version, DateTimeOffset ArrivedAt)
{
    public static PersonView Of(Person person) => new(person.Id, person.Name, person.Role, person.Version, person.ArrivedAt);
}

public record RoleChange(Role Role, int Version);

/// <summary>For the admin. The BFF forwards these, with the admin's token.</summary>
/// <remarks>
/// WHY these aren't intents: one service decides, at once, and there's nobody to wait for (notes/guide.md).
/// WHY we look the admin up, and don't ask the token: this is the one place that knows, so it's never out of date.
/// </remarks>
[Authorize]
public static class PeopleEndpoints
{
    public static async Task<IResult> BeforeAsync(ClaimsPrincipal user, IQuerySession session, CancellationToken cancellation) =>
        await session.LoadAsync<Person>(user.Id(), cancellation) is { Role: Role.Admin }
            ? WolverineContinue.Result()
            : Results.Forbid();

    /// <summary>Everyone who's turned up, the newest first.</summary>
    [WolverineGet("/api/people")]
    public static async Task<IReadOnlyList<PersonView>> List(IQuerySession session, CancellationToken cancellation) =>
        [.. (await session.Query<Person>().OrderByDescending(p => p.ArrivedAt).ToListAsync(cancellation)).Select(PersonView.Of)];

    [WolverinePut("/api/people/{id}/role")]
    public static async Task<(IResult, OutgoingMessages)> Change(
        Guid id, RoleChange change, ClaimsPrincipal user, IDocumentSession session, TimeProvider time, CancellationToken cancellation)
    {
        var stream = await session.Events.FetchForWriting<Person>(id, cancellation);
        if (stream.Aggregate is not { } person) return (Results.NotFound(), []);

        // There's one admin for now, and it's whoever is asking.
        if (change.Role == Role.Admin || person.Role == Role.Admin) return No(400, "There's one admin, and that can't be changed here.");

        // Already so: we've been asked twice, or somebody meant the same thing.
        if (person.Role == change.Role) return (Results.Ok(PersonView.Of(person)), []);

        // Without this, an old request that turns up late could undo a newer one.
        if (person.Version != change.Version) return No(409, $"{person.Name} has changed since you looked. Look again.");

        var changed = new RoleChanged(id, change.Role, user.Id(), time.GetUtcNow());
        stream.AppendOne(changed);
        var now = person.Apply(changed) with { Version = person.Version + 1 };
        return (Results.Ok(PersonView.Of(now)), [new PersonSummary(id, now.Version, now.Role)]);
    }

    public static ProblemDetails OnException(ConcurrencyException _) =>
        new() { Status = 409, Detail = "Somebody else changed them at the same moment. Look again." };

    private static (IResult, OutgoingMessages) No(int status, string why) => (Results.Problem(why, statusCode: status), []);
}
