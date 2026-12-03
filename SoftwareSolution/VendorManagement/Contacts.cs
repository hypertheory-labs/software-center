using System.Security.Claims;
using Marten;
using Microsoft.AspNetCore.Authorization;
using ServiceDefaults;
using VendorMessages;
using Wolverine.Http;

namespace VendorManagement;

/// <param name="CanChange">Whether it's yours to change: only whoever added the vendor can.</param>
public record VendorContact(PointOfContact Contact, bool CanChange);

/// <summary>Who to talk to at a vendor. The BFF forwards this, with the token of whoever is asking.</summary>
/// <remarks>
/// WHY it isn't in what we announce about a vendor: that stays on a stream for good, which is no place for
/// someone's phone number.
/// </remarks>
public static class Contacts
{
    /// <summary>Anyone in the software center. Their role is in the token, and this is the only place that knows.</summary>
    public const string CanSeeThem = nameof(CanSeeThem);

    [Authorize(CanSeeThem)]
    [WolverineGet("/api/vendors/{id}/contact")]
    public static async Task<VendorContact?> Get(
        Guid id, ClaimsPrincipal user, IQuerySession session, CancellationToken cancellation)
    {
        var vendor = await session.LoadAsync<Vendor>(id, cancellation);
        if (vendor is not { Poc: not null, RemovedBy: null }) return null; // which is a 404
        return new VendorContact(vendor.Poc, CanChange: vendor.AddedBy == user.Id());
    }
}
