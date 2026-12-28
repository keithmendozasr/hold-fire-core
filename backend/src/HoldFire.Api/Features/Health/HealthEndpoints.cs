using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace HoldFire.Api.Features.Health;

/// <summary>
/// Liveness and readiness endpoints for the container host (ADR 0002).
/// Liveness runs no checks; readiness runs the checks tagged <see cref="ReadyTag"/>.
/// </summary>
public static class HealthEndpoints
{
    public const string LivePath = "/health/live";

    public const string ReadyPath = "/health/ready";

    public const string ReadyTag = "ready";

    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints
            .MapHealthChecks(LivePath, new HealthCheckOptions { Predicate = _ => false })
            .AllowAnonymous();

        endpoints
            .MapHealthChecks(ReadyPath, new HealthCheckOptions { Predicate = check => check.Tags.Contains(ReadyTag) })
            .AllowAnonymous();

        return endpoints;
    }
}
