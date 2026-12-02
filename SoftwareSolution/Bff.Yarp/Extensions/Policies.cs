namespace Bff.Yarp.Extensions;

public static class Policies
{
    /// <summary>Managers in the software center.</summary>
    public const string ManagesVendors = nameof(ManagesVendors);

    extension(IServiceCollection services)
    {
        public IServiceCollection AddPolicies() => services.AddAuthorizationBuilder()
            .AddPolicy(ManagesVendors, policy => policy
                .RequireClaim("role", "SoftwareCenter")
                .RequireClaim("role", "Manager"))
            .Services;
    }
}
