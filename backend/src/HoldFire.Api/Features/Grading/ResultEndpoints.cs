using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Infrastructure.Authentication;
using HoldFire.Api.Infrastructure.Media;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.Grading;

/// <summary>
/// What the trainee sees of a submitted attempt. The covered and missed points, model and prompt version stay on the
/// server (PRD 0001 Inputs and output).
/// </summary>
public sealed record AttemptResult(
    Guid AttemptId,
    GradingStatus GradingStatus,
    Decision? Decision,
    NoDecisionReason? NoDecisionReason,
    int? Score,
    string? Feedback,
    List<string>? Questions,
    string ImageUrl,
    bool CanRetryGrading);

/// <summary>
/// A result belongs to the account, not to the session that ran the attempt, so a trainee who signs in again still
/// reaches it. Anyone else's attempt, and one that was not submitted, is not found.
/// </summary>
public static class ResultEndpoints
{
    private static readonly AttemptState[] SubmittedStates = [AttemptState.Submitted, AttemptState.NoDecisionSubmitted];

    private enum RetryRefusal
    {
        GradingNotRetryable,
        GradingRetryLimitReached,
    }

    public static IEndpointRouteBuilder MapResultEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var attempts = endpoints
            .MapGroup("/attempts/{id:guid}")
            .RequireAuthorization(AccessPolicies.Trainee);

        attempts.MapGet("/result", GetAsync);
        attempts.MapGet("/result/image", GetImageAsync);
        attempts.MapPost("/grading", RetryAsync);

        return endpoints;
    }

    private static async Task<Results<Ok<AttemptResult>, NotFound>> GetAsync(
        Guid id,
        HoldFireDbContext database,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var result = await AttemptStepRunner.RunAsync(
            database,
            Submitted(database, httpContext, id),
            attempt =>
            {
                GradingRules.Evaluate(attempt, now);

                return null;
            },
            cancellationToken);

        return result.Attempt is { } attempt
            ? TypedResults.Ok(await ToResultAsync(database, attempt, now, cancellationToken))
            : TypedResults.NotFound();
    }

    private static async Task<Results<FileStreamHttpResult, NotFound, ProblemHttpResult>> GetImageAsync(
        Guid id,
        HoldFireDbContext database,
        IMediaStore mediaStore,
        ILoggerFactory loggerFactory,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        AttemptImageResponse.NoStore(httpContext.Response);

        var imageKey = await Submitted(database, httpContext, id)
            .Select(attempt => attempt.ScenarioVersion.ImageKey)
            .SingleOrDefaultAsync(cancellationToken);

        return imageKey is null
            ? TypedResults.NotFound()
            : await AttemptImageResponse.SendAsync(id, imageKey, mediaStore, loggerFactory, cancellationToken);
    }

    /// <summary>Takes no cancellation token on purpose, as with submitting: the retry carries on if the trainee leaves.</summary>
    private static async Task<Results<Ok<AttemptResult>, NotFound, ProblemHttpResult>> RetryAsync(
        Guid id,
        HoldFireDbContext database,
        GradingService grading,
        TimeProvider timeProvider,
        HttpContext httpContext)
    {
        var now = timeProvider.GetUtcNow();
        RetryRefusal? refusal = null;

        // The attempt's concurrency token lets one of two simultaneous retries through. The other runs this step again,
        // finds the attempt already being graded, and is refused.
        var result = await AttemptStepRunner.RunAsync(
            database,
            Submitted(database, httpContext, id),
            async (attempt, token) =>
            {
                GradingRules.Evaluate(attempt, now);
                refusal = await CheckRetryAsync(database, attempt, now, token);

                if (refusal is null)
                {
                    GradingService.Begin(database, attempt, GradingTrigger.TraineeRetry, now);
                }

                return null;
            },
            CancellationToken.None);

        if (result.Attempt is not { } claimed)
        {
            return TypedResults.NotFound();
        }

        if (result.Refusal is not null)
        {
            return Refused(StatusCodes.Status409Conflict, result.Refusal.Value.ToString(), "The attempt changed while this request ran. Try again.");
        }

        if (refusal is { } refused)
        {
            return refused == RetryRefusal.GradingRetryLimitReached
                ? Refused(StatusCodes.Status429TooManyRequests, refused.ToString(), "Grading can be retried again tomorrow.")
                : Refused(StatusCodes.Status409Conflict, refused.ToString(), "Only an attempt that could not be graded can be graded again.");
        }

        await grading.GradeAsync(id, claimed.GradingRunId!.Value, CancellationToken.None);

        var graded = await database.Attempts
            .AsNoTracking()
            .SingleAsync(attempt => attempt.Id == id, CancellationToken.None);

        return TypedResults.Ok(await ToResultAsync(database, graded, timeProvider.GetUtcNow(), CancellationToken.None));
    }

    private static IQueryable<Attempt> Submitted(
        HoldFireDbContext database,
        HttpContext httpContext,
        Guid id)
    {
        var accountId = httpContext.User.GetAccountId();

        return database.Attempts.Where(attempt =>
            attempt.Id == id &&
            attempt.AccountId == accountId &&
            SubmittedStates.Contains(attempt.State));
    }

    private static async Task<RetryRefusal?> CheckRetryAsync(
        HoldFireDbContext database,
        Attempt attempt,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (attempt.GradingStatus != GradingStatus.NotGraded)
        {
            return RetryRefusal.GradingNotRetryable;
        }

        var earlierRetries = await database.GradingRuns
            .Where(run => run.AttemptId == attempt.Id && run.Trigger == GradingTrigger.TraineeRetry)
            .Select(run => run.StartedAt)
            .ToListAsync(cancellationToken);

        return GradingRules.UnderRetryLimit(earlierRetries, now) ? null : RetryRefusal.GradingRetryLimitReached;
    }

    private static async Task<AttemptResult> ToResultAsync(
        HoldFireDbContext database,
        Attempt attempt,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        new(
            attempt.Id,
            attempt.GradingStatus!.Value,
            attempt.Decision,
            attempt.NoDecisionReason,
            attempt.Score,
            attempt.Feedback,
            attempt.Questions,
            $"/attempts/{attempt.Id}/result/image",
            await CheckRetryAsync(database, attempt, now, cancellationToken) is null);

    private static ProblemHttpResult Refused(
        int status,
        string code,
        string title) =>
        TypedResults.Problem(
            statusCode: status,
            title: title,
            extensions: new Dictionary<string, object?> { ["code"] = code });
}
