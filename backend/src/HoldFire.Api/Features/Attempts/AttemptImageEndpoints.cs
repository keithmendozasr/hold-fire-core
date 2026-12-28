using HoldFire.Api.Data;
using HoldFire.Api.Infrastructure.Authentication;
using HoldFire.Api.Infrastructure.Media;
using HoldFire.Api.Infrastructure.Tokens;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.Attempts;

/// <summary>
/// Serving the image moves the attempt on under the same concurrency token as every step, so a second fetch is
/// refused however it is made (PRD 0004 3.1, 3.2). Every refusal is a bare 404, so a probe learns nothing.
/// </summary>
public static class AttemptImageEndpoints
{
    public static string ImageUrl(
        Guid attemptId,
        string token) =>
        $"/attempts/{attemptId}/image?t={Uri.EscapeDataString(token)}";

    public static IEndpointRouteBuilder MapAttemptImageEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints
            .MapGet("/attempts/{id:guid}/image", GetAsync)
            .RequireAuthorization(AccessPolicies.Trainee);

        return endpoints;
    }

    private static async Task<Results<FileStreamHttpResult, NotFound, ProblemHttpResult>> GetAsync(
        Guid id,
        string? t,
        HoldFireDbContext database,
        IMediaStore mediaStore,
        TimeProvider timeProvider,
        ILoggerFactory loggerFactory,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        AttemptImageResponse.NoStore(httpContext.Response);

        var accountId = httpContext.User.GetAccountId();
        var sessionId = httpContext.User.GetSessionId();
        var imageKey = await database.Attempts
            .Where(attempt => attempt.Id == id && attempt.AccountId == accountId && attempt.SessionId == sessionId)
            .Select(attempt => attempt.ScenarioVersion.ImageKey)
            .SingleOrDefaultAsync(cancellationToken);

        if (imageKey is null || string.IsNullOrEmpty(t))
        {
            return TypedResults.NotFound();
        }

        var now = timeProvider.GetUtcNow();
        var result = await AttemptStepRunner.RunOwnedAsync(
            database,
            httpContext.User,
            id,
            async (attempt, token) =>
            {
                var grant = await database.ImageGrants.SingleOrDefaultAsync(g => g.AttemptId == attempt.Id, token);

                if (grant is not { UsedAt: null } || !SecretTokens.Matches(t, grant.TokenHash))
                {
                    AttemptRules.Evaluate(attempt, now);

                    return AttemptRefusal.OutOfOrder;
                }

                var refusal = AttemptRules.ImageServed(attempt, now);

                if (refusal is null)
                {
                    grant.UsedAt = now;
                }

                return refusal;
            },
            cancellationToken);

        if (result is not { Attempt: not null, Refusal: null })
        {
            return TypedResults.NotFound();
        }

        return await AttemptImageResponse.SendAsync(id, imageKey, mediaStore, loggerFactory, cancellationToken);
    }
}
