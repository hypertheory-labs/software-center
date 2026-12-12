using VendorMessages;

namespace VendorManagement;

/// <summary>A vendor was added.</summary>
/// <remarks>
/// WHY one event and not one per field: one thing happened. Later changes get their own events
/// when they can happen: a new contact is ContactChanged.
/// </remarks>
public record VendorAdded(
    Guid VendorId, string Name, string Url, WebDomain Domain, PointOfContact Poc, Guid AddedBy, DateTimeOffset AddedAt);

/// <summary>We said no, because another vendor had the domain.</summary>
/// <remarks>
/// WHY keep a no: that vendor may be removed one day, and then the same request would get a different answer.
/// </remarks>
public record VendorRefused(Guid RequestId, WebDomain Domain, Guid ExistingVendorId, DateTimeOffset RefusedAt);

/// <summary>Accounts Payable has an account for it, so it can be paid (PayingVendors.cs).</summary>
public record PayablesAccountOpened(Guid VendorId, string AccountNumber, DateTimeOffset OpenedAt);

// Removing one (RemovingVendors.cs). It's started, and then either refused or done.

public record VendorRemovalStarted(Guid VendorId, Guid RemovalId, Guid StartedBy, DateTimeOffset StartedAt);

public record VendorRemovalRefused(
    Guid VendorId, Guid RemovalId, VendorRemovalRejection Reason, int ItemCount, DateTimeOffset RefusedAt);

public record VendorRemoved(Guid VendorId, WebDomain Domain, Guid RemovalId, DateTimeOffset RemovedAt);

/// <summary>Whoever added it changed who to talk to there (ChangingContacts.cs).</summary>
/// <remarks>WHY the whole contact, and not the field that changed: they saved a form, and one thing happened.</remarks>
public record ContactChanged(Guid VendorId, Guid RequestId, PointOfContact Poc, Guid ChangedBy, DateTimeOffset ChangedAt);

/// <summary>A vendor as it stands now. Built from its events.</summary>
public partial record Vendor
{
    public Guid Id { get; init; }
    public int Version { get; init; }
    public string Name { get; init; } = "";
    public string Url { get; init; } = "";
    public string Domain { get; init; } = "";
    public PointOfContact? Poc { get; init; }

    /// <summary>How many times the contact has changed. 0 until it has.</summary>
    /// <remarks>
    /// WHY not the vendor's Version: that moves for things that have nothing to do with the contact, like Accounts
    /// Payable opening an account, and whoever is editing the contact would be told it changed when it hadn't.
    /// </remarks>
    public int ContactVersion { get; init; }

    /// <summary>The contact changes we said yes to, so we can say yes again.</summary>
    /// <remarks>WHY only the yeses: every no we give stays true, so asking again gets it anyway (ChangingContacts.cs).</remarks>
    public IReadOnlyList<Guid> ContactChanges { get; init; } = [];

    public Guid AddedBy { get; init; }

    /// <summary>Their number for it. Null until they've given us one.</summary>
    public string? PayablesAccount { get; init; }

    /// <summary>The removal we're waiting to hear from Catalog about, if there is one.</summary>
    public Guid? Removing { get; init; }

    public Guid? RemovedBy { get; init; }

    /// <summary>Removals we said no to, and what we said.</summary>
    public IReadOnlyDictionary<Guid, VendorRemoveRejected> Refused { get; init; } = new Dictionary<Guid, VendorRemoveRejected>();

    public static Vendor Create(VendorAdded e) => new()
    {
        Id = e.VendorId,
        Name = e.Name,
        Url = e.Url,
        Domain = e.Domain.Value,
        Poc = e.Poc,
        AddedBy = e.AddedBy,
    };

    public Vendor Apply(PayablesAccountOpened e) => this with { PayablesAccount = e.AccountNumber };

    public Vendor Apply(VendorRemovalStarted e) => this with { Removing = e.RemovalId };

    public Vendor Apply(VendorRemovalRefused e) => this with
    {
        // A second removal can be refused while the first is still going.
        Removing = Removing == e.RemovalId ? null : Removing,
        Refused = new Dictionary<Guid, VendorRemoveRejected>(Refused)
        {
            [e.RemovalId] = new(e.RemovalId, e.Reason, e.ItemCount),
        },
    };

    public Vendor Apply(VendorRemoved e) => this with { Removing = null, RemovedBy = e.RemovalId };

    public Vendor Apply(ContactChanged e) => this with
    {
        Poc = e.Poc,
        ContactVersion = ContactVersion + 1,
        ContactChanges = [.. ContactChanges, e.RequestId],
    };
}
