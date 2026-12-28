using HoldFire.Api.Data;
using HoldFire.Api.Infrastructure.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;

namespace HoldFire.Api.Features.Library;

public static class LibraryEndpoints
{
    public static IEndpointRouteBuilder MapLibraryEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints
            .MapGet("/library", GetAsync)
            .RequireAuthorization(AccessPolicies.Trainee);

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
