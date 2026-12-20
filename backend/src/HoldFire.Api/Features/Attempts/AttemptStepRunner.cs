using System.Security.Claims;
using HoldFire.Api.Data;
using HoldFire.Api.Infrastructure.Authentication;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.Attempts;

public sealed record AttemptStepResult(
    Attempt? Attempt,
    AttemptRefusal? Refusal);

/// <summary>
/// Bringing the attempt up to date is saved even when the step is refused, so a passed deadline is stored on any
/// request. A save that loses a race (the xmin token) reloads the attempt and runs the step again, so the rules
/// always decide on stored state and two end states are never both recorded.
/// </summary>
public static class AttemptStepRunner
{
    private const int MaxTries = 3;

    public static Task<AttemptStepResult> RunOwnedAsync(
        HoldFireDbContext database,
        ClaimsPrincipal user,
        Guid attemptId,
        Func<Attempt, AttemptRefusal?> step,
        CancellationToken cancellationToken) =>
        RunOwnedAsync(
            database,
            user,
            attemptId,
            (attempt, _) => Task.FromResult(step(attempt)),
            cancellationToken);

    /// <summary>
    /// As <see cref="RunOwnedAsync(HoldFireDbContext, ClaimsPrincipal, Guid, Func{Attempt, AttemptRefusal?}, CancellationToken)"/>,
    /// for a step that reads more of the database. Anything it loads or changes is saved with the attempt, and is
    /// loaded again if the step runs again.
    /// </summary>
    public static Task<AttemptStepResult> RunOwnedAsync(
        HoldFireDbContext database,
        ClaimsPrincipal user,
        Guid attemptId,
        Func<Attempt, CancellationToken, Task<AttemptRefusal?>> step,
        CancellationToken cancellationToken)
    {
        var accountId = user.GetAccountId();
        var sessionId = user.GetSessionId();
        var query = database.Attempts.Where(attempt =>
            attempt.Id == attemptId &&
            attempt.AccountId == accountId &&
            attempt.SessionId == sessionId);

        return RunAsync(database, query, step, cancellationToken);
    }

    public static Task<AttemptStepResult> RunAsync(
        HoldFireDbContext database,
        IQueryable<Attempt> query,
        Func<Attempt, AttemptRefusal?> step,
        CancellationToken cancellationToken) =>
        RunAsync(
            database,
            query,
            (attempt, _) => Task.FromResult(step(attempt)),
            cancellationToken);

    public static async Task<AttemptStepResult> RunAsync(
        HoldFireDbContext database,
        IQueryable<Attempt> query,
        Func<Attempt, CancellationToken, Task<AttemptRefusal?>> step,
        CancellationToken cancellationToken)
    {
        for (var tries = 1; ; tries++)
        {
            var attempt = await query.SingleOrDefaultAsync(cancellationToken);

            if (attempt is null)
            {
                return new AttemptStepResult(null, null);
            }

            var refusal = await step(attempt, cancellationToken);

            try
            {
                await database.SaveChangesAsync(cancellationToken);

                return new AttemptStepResult(attempt, refusal);
            }
            catch (DbUpdateConcurrencyException)
            {
                database.ChangeTracker.Clear();

                if (tries >= MaxTries)
                {
                    return new AttemptStepResult(attempt, AttemptRefusal.ConcurrentUpdate);
                }
            }
        }
    }
}
