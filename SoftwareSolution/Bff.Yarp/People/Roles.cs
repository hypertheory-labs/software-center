using System.Security.Claims;
using Bff.Yarp.Streaming;
using Marten;
using Microsoft.AspNetCore.Authentication;
using PeopleMessages;
using ServiceDefaults;

namespace Bff.Yarp.People;

/// <summary>What somebody can do, as far as the BFF has heard. If there isn't one, they're a newcomer.</summary>
/// <remarks>
/// WHY this copy needs more care than the others: a vendor that can be paid always can be, so an old copy only says no for too
/// long. A role can be taken away, so this one can say yes for too long. For approving software, a moment of that is all right.
/// </remarks>
public record PersonRole(Guid Id, Role Role);

/// <summary>People says what somebody can do now.</summary>
public static class PersonSummaryHandler
{
    public static BrowserEvent Handle(PersonSummary person, IDocumentSession session)
    {
        // "Try": if what we have is as new or newer, this does nothing.
        session.TryUpdateRevision(new PersonRole(person.Id, person.Role), person.Version);

        // Only that it happened, because it can change again. Their page asks who they are.
        return BrowserEvent.For(person.Id, "role-changed", new { person.Version });
    }
}

/// <summary>Gives whoever is signed in their role, on every request, for the policies and the page to look at.</summary>
/// <remarks>
/// WHY on every request: so that taking a role away works now, and not the next time they sign in.
/// WHY a role in the token is thrown away: who you are is the identity provider's to say, and what you can do here isn't.
/// </remarks>
public class RoleFromOurCopy(IQuerySession session) : IClaimsTransformation
{
    public const string Claim = "role";

    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is not ClaimsIdentity { IsAuthenticated: true } identity) return principal;

        var known = await session.LoadAsync<PersonRole>(principal.Id());
        var role = new Claim(Claim, (known?.Role ?? Role.Newcomer).ToString());
        // A new one, because this can be called more than once for a request.
        return new ClaimsPrincipal(new ClaimsIdentity(
            [.. identity.Claims.Where(c => c.Type != Claim), role], identity.AuthenticationType, identity.NameClaimType, Claim));
    }
}
