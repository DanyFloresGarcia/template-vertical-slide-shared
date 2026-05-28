namespace Api.Security.Policies;

public static class AuthorizationPolicies
{
    public const string DefaultPolicy = "DefaultPolicy";

    public static void AddAuthorizationPolicies(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            options.AddPolicy(DefaultPolicy, policy => policy.RequireAuthenticatedUser());
        });
    }
}