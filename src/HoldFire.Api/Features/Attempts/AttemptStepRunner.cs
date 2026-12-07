using System.Security.Claims;
using HoldFire.Api.Data;
using HoldFire.Api.Infrastructure.Authentication;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.Attempts;

/// <summary>What happened when a step ran: the attempt was not found, or it was brought up to date and the step applied or refused.</summary>
public sealed record AttemptStepResult(
    Attempt? Attempt,
    AttemptRefusal? Refusal);

/// <summary>
/// Loads an attempt, runs one step of <see cref="AttemptRules"/> on it and saves it. Changes that bringing the attempt
/// up to date made are saved even when the step is refused, so a closed call window or an inactivity limit is stored on
/// any request. A save that races another request (the xmin token) reloads the attempt and runs the step again on it,
/// so the rules always decide on the stored state and two end states can never both be recorded.
/// </summary>
public static class AttemptStepRunner
{
    private const int MaxTries = 3;

    /// <summary>Runs a step on an attempt that belongs to the signed-in account and was started on this session.</summary>
    public static Task<AttemptStepResult> RunOwnedAsync(
        HoldFireDbContext database,
        ClaimsPrincipal user,
        Guid attemptId,
        Func<Attempt, AttemptRefusal?> step,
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

    public static async Task<AttemptStepResult> RunAsync(
        HoldFireDbContext database,
        IQueryable<Attempt> query,
        Func<Attempt, AttemptRefusal?> step,
        CancellationToken cancellationToken)
    {
        for (var tries = 1; ; tries++)
        {
            var attempt = await query.SingleOrDefaultAsync(cancellationToken);

            if (attempt is null)
            {
                return new AttemptStepResult(null, null);
            }

            var refusal = step(attempt);

            try
            {
                await database.SaveChangesAsync(cancellationToken);

                return new AttemptStepResult(attempt, refusal);
            }
            catch (DbUpdateConcurrencyException) when (tries < MaxTries)
            {
                database.ChangeTracker.Clear();
            }
        }
    }
}
