using Bff.Yarp.People;
using PeopleMessages;

namespace Bff.Yarp.Extensions;

public static class Policies
{
    /// <summary>Managers.</summary>
    public const string ManagesVendors = nameof(ManagesVendors);

    /// <summary>Anyone in the software center.</summary>
    public const string ProposesItems = nameof(ProposesItems);

    /// <summary>Managers. Any of them, whoever proposed the item.</summary>
    public const string ReviewsItems = nameof(ReviewsItems);

    /// <summary>Anyone in the software center. Whose vendor it is, VendorManagement says.</summary>
    public const string ChangesContacts = nameof(ChangesContacts);

    /// <summary>The admin. People looks for itself, too.</summary>
    public const string ChangesRoles = nameof(ChangesRoles);

    extension(IServiceCollection services)
    {
        public IServiceCollection AddPolicies() => services.AddAuthorizationBuilder()
            .AddPolicy(ManagesVendors, policy => policy.RequireClaim(RoleFromOurCopy.Claim, nameof(Role.Manager)))
            .AddPolicy(ProposesItems, policy => policy.RequireClaim(RoleFromOurCopy.Claim, nameof(Role.Member), nameof(Role.Manager)))
            .AddPolicy(ReviewsItems, policy => policy.RequireClaim(RoleFromOurCopy.Claim, nameof(Role.Manager)))
            .AddPolicy(ChangesContacts, policy => policy.RequireClaim(RoleFromOurCopy.Claim, nameof(Role.Member), nameof(Role.Manager)))
            .AddPolicy(ChangesRoles, policy => policy.RequireClaim(RoleFromOurCopy.Claim, nameof(Role.Admin)))
            .Services;
    }
}
