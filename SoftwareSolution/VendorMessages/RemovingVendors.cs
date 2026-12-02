namespace VendorMessages;

/// <summary>Asks VendorManagement to remove a vendor. It has to ask Catalog first, so the answer takes a moment.</summary>
/// <param name="RequestId">Made by whoever asks, and the same every time they ask for this. It's the removal's id too.</param>
public record RemoveVendor(Guid RequestId, Guid VendorId, Guid RemovedBy);

// The answer: exactly one of these, and the same one however often it's asked.
public record VendorRemoveAccepted(Guid RequestId, Guid VendorId);

/// <param name="ItemCount">How many catalog items it still has, when that's the reason.</param>
public record VendorRemoveRejected(Guid RequestId, VendorRemovalRejection Reason, int ItemCount = 0);

public enum VendorRemovalRejection
{
    NoSuchVendor,
    AlreadyRemoved,
    AlreadyBeingRemoved,
    HasItems,

    /// <summary>Catalog didn't say in time, so nothing was removed. Asking again (a new request) may work.</summary>
    CatalogDidNotAnswer,
}

/// <summary>Tells everyone a vendor is gone. Its domain is free again.</summary>
/// <param name="Version">After any VendorSummary for it, whatever order they arrive in.</param>
public record VendorGone(Guid Id, int Version);
