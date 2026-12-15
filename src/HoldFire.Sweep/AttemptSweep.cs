using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HoldFire.Sweep;

public sealed record SweepResult(
    int Updated,
    int Skipped,
    int Failed);

/// <summary>
/// A trainee who went away sends no more requests, so the sweep applies <see cref="AttemptRules.Evaluate"/> to their
/// attempts (PRD 0004 6.1, 6.2). It skips an attempt that a request changed meanwhile, since that request already
/// brought it up to date. An attempt that fails for any other reason is counted and logged by id only, so one bad row
/// cannot stop the rest from being swept.
/// </summary>
public static class AttemptSweep
{
    public static async Task<SweepResult> RunAsync(
        HoldFireDbContext database,
        DateTimeOffset now,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var inactiveSince = now - AttemptRules.InactivityLimit;

        // Only a superset: the deadlines in the image states are left to Evaluate, so they have one home.
        var candidates = await database.Attempts
            .Where(attempt =>
                !AttemptRules.TerminalStates.Contains(attempt.State) &&
                (attempt.LastActivityAt <= inactiveSince ||
                    attempt.State == AttemptState.ImageServed ||
                    attempt.State == AttemptState.ImageShown))
            .Select(attempt => attempt.Id)
            .ToListAsync(cancellationToken);
        var updated = 0;
        var skipped = 0;
        var failed = 0;

        foreach (var attemptId in candidates)
        {
            try
            {
                var attempt = await database.Attempts.SingleOrDefaultAsync(a => a.Id == attemptId, cancellationToken);

                if (attempt is not null && AttemptRules.Evaluate(attempt, now))
                {
                    await database.SaveChangesAsync(cancellationToken);
                    updated++;
                }
            }
            catch (DbUpdateConcurrencyException)
            {
                skipped++;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failed++;
                logger.LogError(
                    "Attempt sweep could not update attempt {AttemptId}: {ExceptionType}.",
                    attemptId,
                    exception.GetType().Name);
            }
            finally
            {
                database.ChangeTracker.Clear();
            }
        }

        return new SweepResult(updated, skipped, failed);
    }
}
