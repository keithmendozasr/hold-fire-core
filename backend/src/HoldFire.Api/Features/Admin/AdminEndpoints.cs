using HoldFire.Api.Infrastructure.Authentication;

namespace HoldFire.Api.Features.Admin;

/// <summary>Every admin API goes in this group, which refuses anyone not signed in as an admin (PRD 0002 15.1).</summary>
public static class AdminEndpoints
{
    public const string Prefix = "/admin";

    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints
            .MapGroup(Prefix)
            .RequireAuthorization(AccessPolicies.Admin)
            .MapAccounts()
            .MapAttempts()
            .MapAuditLog();

        return endpoints;
    }
}
