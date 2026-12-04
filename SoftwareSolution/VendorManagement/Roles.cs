using Marten;
using PeopleMessages;

namespace VendorManagement;

/// <summary>What somebody can do, as far as we've heard from People. If there isn't one, they're a newcomer.</summary>
public record PersonRole(Guid Id, Role Role);

/// <summary>People says what somebody can do now.</summary>
public static class PersonSummaryHandler
{
    // "Try": if what we have is as new or newer, this does nothing.
    public static void Handle(PersonSummary person, IDocumentSession session) =>
        session.TryUpdateRevision(new PersonRole(person.Id, person.Role), person.Version);
}
