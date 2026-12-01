using System.Security.Claims;
using Domain.Users;

namespace Api.Auth;

/// <summary>
/// Reusable authorization policies, hierarchical (Admin > Contributeur > Membre). Use as
/// <c>[Authorize(Policy = AuthPolicies.Admin)]</c> on controllers/actions for future features.
/// </summary>
public static class AuthPolicies
{
    public const string Member = "RequireMember";
    public const string Contributor = "RequireContributor";
    public const string Admin = "RequireAdmin";

    public static IServiceCollection AddTgftAuthorization(this IServiceCollection services)
    {
        services.AddAuthorizationBuilder()
            .AddPolicy(Member, p => p.RequireAuthenticatedUser())
            .AddPolicy(Contributor, p => p.RequireAuthenticatedUser()
                .RequireAssertion(c => RankAtLeast(c.User, Role.Contributeur)))
            .AddPolicy(Admin, p => p.RequireAuthenticatedUser()
                .RequireAssertion(c => RankAtLeast(c.User, Role.Admin)));
        return services;
    }

    /// <summary>Local user id from the "sub" claim, or null when absent/unparsable.</summary>
    public static long? UserId(this ClaimsPrincipal user) =>
        long.TryParse(user.FindFirstValue("sub"), out long id) ? id : null;

    private static bool RankAtLeast(ClaimsPrincipal user, Role min) =>
        Enum.TryParse(user.FindFirstValue("role"), out Role role) && role >= min;
}
