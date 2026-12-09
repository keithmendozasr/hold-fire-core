using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Sweep;

public sealed record SweepResult(
    int Updated,
    int Skipped);

/// <summary>
/// A trainee who went away sends no more requests, so the sweep applies <see cref="AttemptRules.Evaluate"/> to their
/// attempts (PRD 0004 6.1, 6.2). It skips an attempt that a request changed meanwhile, since that request already
/// brought it up to date.
/// </summary>
public static class AttemptSweep
{
    public static async Task<SweepResult> RunAsync(
        HoldFireDbContext database,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var inactiveSince = now - AttemptRules.InactivityLimit;
        var windowClosedBefore = now - AttemptRules.CallTime - AttemptRules.CallTolerance;
        var candidates = await database.Attempts
            .Where(attempt =>
                !AttemptRules.TerminalStates.Contains(attempt.State) &&
                (attempt.LastActivityAt <= inactiveSince ||
                    (attempt.State == AttemptState.ImageShown && attempt.ImageHiddenAt < windowClosedBefore)))
            .Select(attempt => attempt.Id)
            .ToListAsync(cancellationToken);
        var updated = 0;
        var skipped = 0;

        foreach (var attemptId in candidates)
        {
            var attempt = await database.Attempts.SingleOrDefaultAsync(a => a.Id == attemptId, cancellationToken);

            try
            {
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
            finally
            {
                database.ChangeTracker.Clear();
            }
        }

        return new SweepResult(updated, skipped);
    }
}
