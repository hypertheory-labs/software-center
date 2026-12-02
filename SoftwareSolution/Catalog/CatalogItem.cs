using CatalogMessages;

namespace Catalog;

// What can happen to an item: it's proposed, a manager decides, once, and if it was a yes it can be retired.

public record ItemProposed(
    Guid ItemId, Guid VendorId, string Name, string Release, string Description, Guid ProposedBy, DateTimeOffset ProposedAt);

/// <param name="RequestId">The review that decided it, so that review can be answered again.</param>
public record ItemApproved(Guid ItemId, Guid RequestId, Guid ApprovedBy, DateTimeOffset ApprovedAt);

/// <summary>A manager said yes, and we said not yet. The item is still waiting.</summary>
/// <remarks>WHY keep it: the reason will go away, and then the same request would get a different answer.</remarks>
public record ApprovalRefused(Guid ItemId, Guid RequestId, CatalogRejection Reason, DateTimeOffset RefusedAt);

public record ItemTurnedDown(Guid ItemId, Guid VendorId, Guid RequestId, string? Reason, Guid TurnedDownBy, DateTimeOffset TurnedDownAt);

/// <summary>It was proposed when its vendor was closed to new items, so it never got to a manager.</summary>
/// <remarks>
/// WHY keep a no: the vendor might open again, and then the same request would get a different answer.
/// </remarks>
public record ProposalRefused(Guid ItemId, Guid VendorId, CatalogRejection Reason, DateTimeOffset RefusedAt);

public record ItemRetired(Guid ItemId, Guid VendorId, Guid RequestId, Guid RetiredBy, DateTimeOffset RetiredAt);

/// <summary>An item as it stands now. Built from its events.</summary>
public partial record CatalogItem
{
    public Guid Id { get; init; }
    public int Version { get; init; }
    public Guid VendorId { get; init; }
    public string Name { get; init; } = "";
    public string Release { get; init; } = "";
    public string Description { get; init; } = "";
    public ItemStatus Status { get; init; }
    public Guid? DecidedByRequest { get; init; }
    public string? Reason { get; init; }
    public Guid? RetiredByRequest { get; init; }
    public CatalogRejection Rejection { get; init; } = CatalogRejection.TurnedDown;

    /// <summary>Approvals we said "not yet" to, and why.</summary>
    public IReadOnlyDictionary<Guid, CatalogRejection> RefusedApprovals { get; init; } = new Dictionary<Guid, CatalogRejection>();

    public static CatalogItem Create(ItemProposed e) => new()
    {
        Id = e.ItemId, VendorId = e.VendorId, Name = e.Name, Release = e.Release, Description = e.Description,
    };

    public static CatalogItem Create(ProposalRefused e) => new()
    {
        Id = e.ItemId, VendorId = e.VendorId, Status = ItemStatus.TurnedDown, Rejection = e.Reason,
    };

    public CatalogItem Apply(ItemApproved e) => this with { Status = ItemStatus.Approved, DecidedByRequest = e.RequestId };

    public CatalogItem Apply(ApprovalRefused e) => this with
    {
        RefusedApprovals = new Dictionary<Guid, CatalogRejection>(RefusedApprovals) { [e.RequestId] = e.Reason },
    };

    public CatalogItem Apply(ItemTurnedDown e) =>
        this with { Status = ItemStatus.TurnedDown, DecidedByRequest = e.RequestId, Reason = e.Reason };

    public CatalogItem Apply(ItemRetired e) => this with { Status = ItemStatus.Retired, RetiredByRequest = e.RequestId };

    /// <summary>What everyone else is told. The version is the one this will be once it's saved.</summary>
    public CatalogItemSummary Summary(int version) => new(Id, version, VendorId, Name, Release, Description, Status);

    /// <summary>The answer to whoever proposed it. Nothing, until a manager has decided.</summary>
    public object? AnswerToProposal() => Status switch
    {
        // Retired later is still a yes: the same request gets the same answer.
        ItemStatus.Approved or ItemStatus.Retired => new CatalogRequestAccepted(Id, Id),
        ItemStatus.TurnedDown => new CatalogRequestRejected(Id, Rejection, Reason),
        _ => null,
    };
}
