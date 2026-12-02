using VendorMessages;

namespace VendorManagement;

/// <summary>A vendor was added.</summary>
/// <remarks>
/// WHY one event and not one per field: one thing happened. Later changes (a new contact, a
/// new URL) get their own events when they can happen.
/// </remarks>
public record VendorAdded(
    Guid VendorId, string Name, string Url, WebDomain Domain, PointOfContact Poc, Guid AddedBy, DateTimeOffset AddedAt);

/// <summary>A vendor as it stands now. Built from its events.</summary>
public partial record Vendor
{
    public Guid Id { get; init; }
    public int Version { get; init; }
    public string Name { get; init; } = "";
    public string Url { get; init; } = "";
    public string Domain { get; init; } = "";
    public PointOfContact? Poc { get; init; }
    public Guid AddedBy { get; init; }

    public static Vendor Create(VendorAdded e) => new()
    {
        Id = e.VendorId,
        Name = e.Name,
        Url = e.Url,
        Domain = e.Domain.Value,
        Poc = e.Poc,
        AddedBy = e.AddedBy,
    };
}
