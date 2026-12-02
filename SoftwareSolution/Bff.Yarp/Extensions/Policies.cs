namespace Bff.Yarp.Extensions;

public static class Policies
{
    /// <summary>Managers in the software center.</summary>
    public const string ManagesVendors = nameof(ManagesVendors);

    /// <summary>Anyone in the software center.</summary>
    public const string ProposesItems = nameof(ProposesItems);

    /// <summary>Managers in the software center. Any of them, whoever proposed the item.</summary>
    public const string ReviewsItems = nameof(ReviewsItems);

    extension(IServiceCollection services)
    {
        public IServiceCollection AddPolicies() => services.AddAuthorizationBuilder()
            .AddPolicy(ManagesVendors, policy => policy
                .RequireClaim("role", "SoftwareCenter")
                .RequireClaim("role", "Manager"))
            .AddPolicy(ProposesItems, policy => policy.RequireClaim("role", "SoftwareCenter"))
            .AddPolicy(ReviewsItems, policy => policy
                .RequireClaim("role", "SoftwareCenter")
                .RequireClaim("role", "Manager"))
            .Services;
    }
}
