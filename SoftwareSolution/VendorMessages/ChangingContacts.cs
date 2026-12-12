namespace VendorMessages;

/// <summary>Asks VendorManagement to change who to talk to at a vendor. Only whoever added the vendor can.</summary>
/// <param name="RequestId">Made by whoever asks, and the same every time they ask for this.</param>
/// <param name="ContactVersion">
/// Which version of the contact they were looking at (GET /api/vendors/{id}/contact). It's the contact's own, so
/// nothing else that happens to the vendor makes it old. WHY not "Version": Wolverine reads a Version on a command
/// as the version of the whole vendor it expects, and that's the one thing this isn't.
/// </param>
/// <param name="ChangedBy">The person who asked, by our id for them (UserId).</param>
public record ChangeContact(Guid RequestId, Guid VendorId, PointOfContact Poc, int ContactVersion, Guid ChangedBy);

// The answer: exactly one of these, and the same one however often it's asked.
public record ContactChangeAccepted(Guid RequestId, Guid VendorId);

/// <remarks>
/// WHY it doesn't say what the contact is now, when it's changed since they looked: whoever asked may keep the answer
/// for good, and that's no place for a phone number. They can ask for the contact.
/// </remarks>
public record ContactChangeRejected(Guid RequestId, ContactChangeRejection Reason);

public enum ContactChangeRejection
{
    /// <summary>We don't have it, or it's been removed.</summary>
    NoSuchVendor,

    /// <summary>Somebody else added it.</summary>
    NotYours,

    ChangedSinceYouLooked,
}
