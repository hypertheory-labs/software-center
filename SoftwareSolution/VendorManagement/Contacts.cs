using System.Security.Claims;
using Marten;
using Microsoft.AspNetCore.Authorization;
using PeopleMessages;
using ServiceDefaults;
using VendorMessages;
using Wolverine.Http;

namespace VendorManagement;

/// <param name="CanChange">Whether it's yours to change: only whoever added the vendor can.</param>
/// <param name="Version">Send this back when you change it: it says what you were looking at.</param>
public record VendorContact(PointOfContact Contact, bool CanChange, int Version);

/// <summary>Who to talk to at a vendor. The BFF forwards this, with the token of whoever is asking.</summary>
/// <remarks>
/// WHY it isn't in what we announce about a vendor: that stays on a stream for good, which is no place for
/// someone's phone number.
/// WHY the token isn't asked what they can do: it only says who they are. That's People's to say, and we have a copy.
/// </remarks>
public static class Contacts
{
    /// <summary>Anyone in the software center can see them.</summary>
    public static async Task<IResult> BeforeAsync(ClaimsPrincipal user, IQuerySession session, CancellationToken cancellation) =>
        await session.LoadAsync<PersonRole>(user.Id(), cancellation) is { Role: Role.Member or Role.Manager }
            ? WolverineContinue.Result()
            : Results.Forbid();

    [Authorize]
    [WolverineGet("/api/vendors/{id}/contact")]
    public static async Task<VendorContact?> Get(
        Guid id, ClaimsPrincipal user, IQuerySession session, CancellationToken cancellation)
    {
        var vendor = await session.LoadAsync<Vendor>(id, cancellation);
        if (vendor is not { Poc: not null, RemovedBy: null }) return null; // which is a 404
        return new VendorContact(vendor.Poc, CanChange: vendor.AddedBy == user.Id(), vendor.ContactVersion);
    }
}
