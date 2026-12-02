using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace Bff.Yarp.Vendors;

/// <param name="Version">Send this back with an add-vendor intent: it says what you were looking at.</param>
public record VendorListView(int Version, IReadOnlyList<ListedVendor> Vendors);

/// <summary>Reading vendors. They only change through intents (Intents/AddVendor.cs).</summary>
[Authorize]
public static class VendorEndpoints
{
    [WolverineGet("/api/vendors")]
    public static async Task<VendorListView> List(IQuerySession session, CancellationToken cancellation)
    {
        var list = await session.LoadAsync<VendorList>(VendorList.TheOne, cancellation) ?? VendorList.Empty;
        return new VendorListView(list.Version, list.Vendors);
    }
}
