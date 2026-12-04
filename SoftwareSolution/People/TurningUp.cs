using JasperFx;
using Marten;
using PeopleMessages;
using ServiceDefaults;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace People;

/// <summary>Who the first admin will be, by their <c>sub</c>. It counts when they turn up, if there's no admin.</summary>
public record FirstAdmin(string? Sub);

/// <summary>Somebody signed in somewhere. Usually we know them already, and nothing happens.</summary>
public static class PersonTurnedUpHandler
{
    // The same person, twice at once: the second save fails, and trying again finds them.
    public static void Configure(HandlerChain chain) => chain
        .OnException<ConcurrencyException>()
        .Or<Marten.Exceptions.ExistingStreamIdCollisionException>()
        .RetryTimes(3);

    public static async Task<OutgoingMessages> Handle(
        PersonTurnedUp arrival, IDocumentSession session, FirstAdmin first, TimeProvider time, CancellationToken cancellation)
    {
        var id = UserId.FromSub(arrival.Sub);
        var person = await session.Events.FetchForWriting<Person>(id, cancellation);
        var now = time.GetUtcNow();

        if (person.Aggregate is null) person.AppendOne(new PersonArrived(id, arrival.Sub, arrival.Name, now));

        if (arrival.Sub != first.Sub || await session.Query<Person>().AnyAsync(p => p.Role == Role.Admin, cancellation))
            return []; // and nobody is told: if you haven't heard of someone, they're a newcomer

        person.AppendOne(new BecameFirstAdmin(id, now));
        return [new PersonSummary(id, (person.Aggregate?.Version ?? 1) + 1, Role.Admin)];
    }
}
