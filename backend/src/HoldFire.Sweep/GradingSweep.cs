using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Features.Grading;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HoldFire.Sweep;

public sealed record GradingSweepResult(
    int Tried,
    int GivenUp,
    int Skipped,
    int Failed);

/// <summary>
/// Tries interrupted grading once more, and gives up on an attempt whose scheduled try was itself interrupted
/// (PRD 0005 10.4). Attempts go one at a time and the clock is read for each, since each can wait on the model for
/// over a minute.
/// </summary>
public static class GradingSweep
{
    public static async Task<GradingSweepResult> RunAsync(
        HoldFireDbContext database,
        GradingService grading,
        TimeProvider timeProvider,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var startedBefore = timeProvider.GetUtcNow() - GradingRules.InterruptedAfter;
        var candidates = await database.Attempts
            .Where(attempt => attempt.GradingStatus == GradingStatus.Pending && attempt.GradingStartedAt <= startedBefore)
            .OrderBy(attempt => attempt.GradingStartedAt)
            .Select(attempt => attempt.Id)
            .ToListAsync(cancellationToken);
        var tried = 0;
        var givenUp = 0;
        var skipped = 0;
        var failed = 0;

        foreach (var attemptId in candidates)
        {
            try
            {
                var claimed = await ClaimAsync(database, attemptId, timeProvider.GetUtcNow(), cancellationToken);

                switch (claimed)
                {
                    case { GradingStatus: GradingStatus.Pending, GradingRunId: { } runId }:
                        await grading.GradeAsync(attemptId, runId, cancellationToken);
                        tried++;
                        break;

                    case { GradingStatus: GradingStatus.NotGraded }:
                        givenUp++;
                        break;

                    default:
                        skipped++;
                        break;
                }
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                failed++;
                logger.LogError(
                    "Grading sweep could not process attempt {AttemptId}: {ExceptionType}.",
                    attemptId,
                    exception.GetType().Name);
            }
            finally
            {
                database.ChangeTracker.Clear();
            }
        }

        return new GradingSweepResult(tried, givenUp, skipped, failed);
    }

    /// <summary>Null when a request or another sweep got to the attempt first.</summary>
    private static async Task<Attempt?> ClaimAsync(
        HoldFireDbContext database,
        Guid attemptId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var claimed = false;
        var result = await AttemptStepRunner.RunAsync(
            database,
            database.Attempts.Where(attempt => attempt.Id == attemptId),
            attempt =>
            {
                claimed = GradingRules.IsInterrupted(attempt, now);
                GradingRules.Evaluate(attempt, now);

                if (claimed && attempt.GradingStatus == GradingStatus.Pending)
                {
                    GradingService.Begin(database, attempt, GradingTrigger.Scheduled, now);
                }

                return null;
            },
            cancellationToken);

        return claimed && result.Refusal is null ? result.Attempt : null;
    }
}
