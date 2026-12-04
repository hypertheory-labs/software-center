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

    extension(IServiceCollection services)
    {
        public IServiceCollection AddPolicies() => services.AddAuthorizationBuilder()
            .AddPolicy(ManagesVendors, policy => policy.RequireClaim(RoleFromOurCopy.Claim, nameof(Role.Manager)))
            .AddPolicy(ProposesItems, policy => policy.RequireClaim(RoleFromOurCopy.Claim, nameof(Role.Member), nameof(Role.Manager)))
            .AddPolicy(ReviewsItems, policy => policy.RequireClaim(RoleFromOurCopy.Claim, nameof(Role.Manager)))
            .Services;
    }
}
