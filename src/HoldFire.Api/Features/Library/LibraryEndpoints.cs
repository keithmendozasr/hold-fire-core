using HoldFire.Api.Data;
using HoldFire.Api.Infrastructure.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;

namespace HoldFire.Api.Features.Library;

/// <summary>The trainee's library (PRD 0004 UF3.1 to UF3.5).</summary>
public static class LibraryEndpoints
{
    public static IEndpointRouteBuilder MapLibraryEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints
            .MapGet("/library", GetAsync)
            .RequireAuthorization();

        return endpoints;
    }

    private static async Task<Ok<TraineeLibrary>> GetAsync(
        HoldFireDbContext database,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await LibraryLoader.LoadAsync(
            database,
            httpContext.User.GetAccountId()!.Value,
            timeProvider.GetUtcNow(),
            cancellationToken));
}
