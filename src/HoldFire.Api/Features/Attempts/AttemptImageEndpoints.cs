using HoldFire.Api.Data;
using HoldFire.Api.Infrastructure.Authentication;
using HoldFire.Api.Infrastructure.Media;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;

namespace HoldFire.Api.Features.Attempts;

/// <summary>
/// Serves an attempt's image once (PRD 0004 2.1, 3.1, 3.2). The link Ready returns carries a single-use token bound
/// to the attempt. The image is served only to the attempt's account on its session, only with that token, and only
/// while the attempt is waiting for its image; serving it moves the attempt on, under the same concurrency token as
/// every step, so a second fetch is refused however it is made. The image is shown from the moment the bytes are
/// served. Every refusal is a bare 404, so a probe learns nothing, and nothing is cacheable.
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
            .RequireAuthorization();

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
        NoStore(httpContext.Response);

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

        var image = await mediaStore.OpenAsync(imageKey, cancellationToken);

        if (image is null)
        {
            loggerFactory
                .CreateLogger(typeof(AttemptImageEndpoints))
                .LogError("The image for attempt {AttemptId} is missing from the media store.", id);

            return TypedResults.Problem(statusCode: StatusCodes.Status500InternalServerError);
        }

        var now = timeProvider.GetUtcNow();
        var result = await AttemptStepRunner.RunOwnedAsync(
            database,
            httpContext.User,
            id,
            async (attempt, token) =>
            {
                var grant = await database.ImageGrants.SingleOrDefaultAsync(g => g.AttemptId == attempt.Id, token);

                if (grant is not { UsedAt: null } || !ImageTokens.Matches(t, grant.TokenHash))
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
            await image.DisposeAsync();

            return TypedResults.NotFound();
        }

        return TypedResults.Stream(image.Content, image.ContentType);
    }

    private static void NoStore(HttpResponse response)
    {
        response.Headers.CacheControl = "no-store, private";
        response.Headers.Pragma = "no-cache";
        response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
    }
}
