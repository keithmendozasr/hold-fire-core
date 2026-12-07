using HoldFire.Api.Data;
using HoldFire.Api.Infrastructure.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.Disclaimer;

/// <summary>The one-time training-aid disclaimer acknowledgment, stored with the account (PRD 0004 UF1.1).</summary>
public static class DisclaimerEndpoints
{
    public static IEndpointRouteBuilder MapDisclaimerEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints
            .MapPost("/me/disclaimer", AcknowledgeAsync)
            .RequireAuthorization();

        return endpoints;
    }

    /// <summary>Records the first acknowledgment; acknowledging again keeps the original time.</summary>
    private static async Task<NoContent> AcknowledgeAsync(
        HoldFireDbContext database,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var accountId = httpContext.User.GetAccountId();

        await database.Accounts
            .Where(account => account.Id == accountId && account.DisclaimerAcknowledgedAt == null)
            .ExecuteUpdateAsync(
                update => update.SetProperty(account => account.DisclaimerAcknowledgedAt, timeProvider.GetUtcNow()),
                cancellationToken);

        return TypedResults.NoContent();
    }
}
