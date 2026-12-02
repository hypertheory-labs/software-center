namespace CatalogMessages;

/// <summary>Asks for an item to go in the catalog. The answer comes when a manager has reviewed it.</summary>
/// <param name="RequestId">
/// Made by whoever asks, and the same every time they ask for this. It's the item's id too.
/// </param>
/// <param name="VendorId">
/// Whoever asks has seen this vendor announced, so there was one. The catalog only knows whether it
/// has been closed to new items since (ClosingVendors.cs).
/// </param>
/// <param name="Release">What the vendor calls this version of it: "2026.2". A new one is a new item.</param>
public record ProposeItem(Guid RequestId, Guid VendorId, string Name, string Release, string Description, Guid ProposedBy);

/// <summary>A manager's yes or no to a proposed item.</summary>
/// <param name="Reason">For whoever proposed it, when it's a no.</param>
public record ReviewItem(Guid RequestId, Guid ItemId, bool Approve, string? Reason, Guid ReviewedBy);

/// <summary>A manager takes an approved item out of the catalog.</summary>
public record RetireItem(Guid RequestId, Guid ItemId, Guid RetiredBy);

// The answer to any of those: exactly one of these, and the same one however often it's asked.
public record CatalogRequestAccepted(Guid RequestId, Guid ItemId);

/// <param name="Words">What the manager said, when that's the reason.</param>
public record CatalogRequestRejected(Guid RequestId, CatalogRejection Reason, string? Words = null);

public enum CatalogRejection
{
    /// <summary>To a proposal: a manager said no.</summary>
    TurnedDown,

    /// <summary>To a proposal: the vendor is being removed, or has been.</summary>
    VendorClosed,

    // To a review:
    AlreadyApproved,
    AlreadyTurnedDown,

    // To retiring one:
    NotApproved,
    AlreadyRetired,

    // To either of those:
    NoSuchItem,

    /// <summary>To approving one: its vendor can't be paid yet. It's still waiting, and can be approved later.</summary>
    VendorCannotBePaidYet,
}

public enum ItemStatus { Proposed, Approved, TurnedDown, Retired }

/// <summary>What the catalog tells everyone about an item, each time it changes: all of it, as of a version.</summary>
/// <remarks>
/// WHY all of it, and not what changed: these can arrive out of order or more than once. With the
/// whole thing and a version, whoever keeps a copy just keeps the newest.
/// </remarks>
public record CatalogItemSummary(
    Guid Id, int Version, Guid VendorId, string Name, string Release, string Description, ItemStatus Status);
