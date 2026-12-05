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

/// <summary>The admin asks for somebody to be something else.</summary>
/// <param name="Version">Which version of them the admin was looking at. An old request can't undo a newer one.</param>
/// <param name="ChangedBy">Who's asking. People looks them up, and doesn't take anyone's word that they're the admin.</param>
/// <remarks>WHY no name: the BFF has one for its own page, and nothing here needs it.</remarks>
public record ChangeRole(Guid RequestId, Guid PersonId, Role Role, int Version, Guid ChangedBy);

// The answer: exactly one of these, and the same one however often it's asked.
public record RoleChangeAccepted(Guid RequestId, Guid PersonId);

public record RoleChangeRejected(Guid RequestId, RoleRejection Reason);

public enum RoleRejection
{
    /// <summary>Only the admin can change what somebody is.</summary>
    NotTheAdmin,

    /// <summary>There's one admin, and it can't be changed this way.</summary>
    OneAdmin,

    /// <summary>They've changed since the admin looked.</summary>
    ChangedSinceYouLooked,

    /// <summary>Nobody by that id has turned up.</summary>
    NoSuchPerson,
}
