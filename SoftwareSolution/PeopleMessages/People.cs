namespace PeopleMessages;

/// <summary>What you can do here. You have one of these, and if we've never heard of you, it's the first.</summary>
// The numbers are in messages that are kept for good, so add to the end.
public enum Role
{
    /// <summary>Can look around.</summary>
    Newcomer,

    /// <summary>In the Software Center: can propose items.</summary>
    Member,

    /// <summary>Can do what a member can, and looks after vendors, and decides about items.</summary>
    Manager,

    /// <summary>Says what everyone else is, and can't do any of the rest.</summary>
    Admin,
}

/// <summary>Somebody signed in to an app. It's sent every time, so most of them aren't news.</summary>
/// <param name="Sub">Who the identity provider says they are. Our id for them is worked out from it.</param>
/// <remarks>This has a name in it, so its stream (PEOPLE-ARRIVALS) forgets each one when People has it.</remarks>
public record PersonTurnedUp(string Sub, string Name);

/// <summary>What People tells everyone about somebody, each time their role changes.</summary>
/// <remarks>
/// WHY a version: a role can be given and taken away again, and these can arrive out of order. Keep the newest.
/// WHY no name: this stays on a stream for good, and nobody who listens needs one.
/// </remarks>
public record PersonSummary(Guid Id, int Version, Role Role);
