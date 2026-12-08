using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Sweep;

public sealed record SweepResult(
    int Updated,
    int Skipped);

/// <summary>
/// Ends attempts nobody will come back to (PRD 0004 4.3, 6.1, 6.2). An attempt is brought up to date whenever a
/// request touches it, but one whose trainee simply went away gets no more requests; the sweep applies the same
/// <see cref="AttemptRules.Evaluate"/> to those, so reports see them abandoned or recorded as a distraction
/// "no decision". It saves each attempt with its concurrency token and skips one that a request changed meanwhile:
/// that request already brought it up to date.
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
