using VendorMessages;
using Wolverine.Marten;

namespace Catalog;

/// <summary>A vendor we've heard can be paid. One that isn't here can't be, as far as we know.</summary>
/// <remarks>
/// WHY our own copy, and not asking VendorManagement: then nobody could approve anything while it's down.
/// The copy can be behind, but a vendor never stops being payable, so it can only be wrong by saying no.
/// </remarks>
public record PayableVendor(Guid Id);

public static class PayableVendorHandler
{
    // Heard twice, it's stored twice, and it's the same thing.
    public static IMartenOp Handle(VendorSummary vendor) =>
        vendor.CanBePaid ? MartenOps.Store(new PayableVendor(vendor.Id)) : MartenOps.Nothing();
}
