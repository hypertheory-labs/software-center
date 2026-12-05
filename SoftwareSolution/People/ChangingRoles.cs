using System.Security.Claims;
using JasperFx;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PeopleMessages;
using ServiceDefaults;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Http;
using Wolverine.Runtime.Handlers;

namespace People;

/// <param name="Version">Send this back when you change their role: it says what you were looking at.</param>
public record PersonView(Guid Id, string Name, Role Role, int Version, DateTimeOffset ArrivedAt)
{
    public static PersonView Of(Person person) => new(person.Id, person.Name, person.Role, person.Version, person.ArrivedAt);
}

/// <summary>What People said to a request, kept so that asking again gets the same answer.</summary>
/// <param name="Id">The request's id.</param>
/// <param name="Reason">Why not, if it was a no.</param>
/// <remarks>
/// WHY keep it: a role can be changed back. Without this, a yes that got lost, asked again after somebody else had changed
/// them, would be a no.
/// WHY not an event on the person: every event counts toward their version, so a no would change it, and the admin's next try
/// would fail.
/// </remarks>
public record RoleAnswer(Guid Id, Guid PersonId, RoleRejection? Reason)
{
    public object Message() => Reason is { } no ? new RoleChangeRejected(Id, no) : new RoleChangeAccepted(Id, PersonId);
}

/// <summary>The admin asks for somebody to be something else. The BFF sends it, as an intent.</summary>
/// <remarks>WHY we look the admin up, and don't take the command's word for it: this is the one place that knows.</remarks>
public static class ChangeRoleHandler
{
    // Two requests about one person at once: the second save fails, and trying again finds them changed.
    public static void Configure(HandlerChain chain) => chain.OnException<ConcurrencyException>().RetryTimes(3);

    public static async Task<OutgoingMessages> Handle(
        ChangeRole command, IDocumentSession session, TimeProvider time, CancellationToken cancellation)
    {
        // Asked again: say what we said the first time.
        if (await session.LoadAsync<RoleAnswer>(command.RequestId, cancellation) is { } said) return [said.Message()];

        var (answer, summary) = await Decide(command, session, time, cancellation);
        session.Store(answer);
        return summary is null ? [answer.Message()] : [answer.Message(), summary];
    }

    private static async Task<(RoleAnswer, PersonSummary?)> Decide(
        ChangeRole command, IDocumentSession session, TimeProvider time, CancellationToken cancellation)
    {
        RoleAnswer Yes() => new(command.RequestId, command.PersonId, null);
        RoleAnswer No(RoleRejection why) => new(command.RequestId, command.PersonId, why);

        if (await session.LoadAsync<Person>(command.ChangedBy, cancellation) is not { Role: Role.Admin }) return (No(RoleRejection.NotTheAdmin), null);

        var stream = await session.Events.FetchForWriting<Person>(command.PersonId, cancellation);
        if (stream.Aggregate is not { } person) return (No(RoleRejection.NoSuchPerson), null);

        // There's one admin for now, and it's whoever is asking.
        if (command.Role == Role.Admin || person.Role == Role.Admin) return (No(RoleRejection.OneAdmin), null);

        // Already so: somebody meant the same thing.
        if (person.Role == command.Role) return (Yes(), null);

        // Without this, an old request that turns up late could undo a newer one.
        if (person.Version != command.Version) return (No(RoleRejection.ChangedSinceYouLooked), null);

        var changed = new RoleChanged(person.Id, command.Role, command.ChangedBy, time.GetUtcNow());
        stream.AppendOne(changed);
        var now = person.Apply(changed) with { Version = person.Version + 1 };
        return (Yes(), new PersonSummary(now.Id, now.Version, now.Role));
    }
}

/// <summary>For the admin. The BFF forwards this, with the admin's token.</summary>
/// <remarks>WHY we look the admin up, and don't ask the token: this is the one place that knows, so it's never out of date.</remarks>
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
}
