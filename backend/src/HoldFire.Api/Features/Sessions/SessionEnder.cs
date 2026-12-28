using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.Sessions;

/// <summary>
/// The one way sessions end (ADR 0005): sign-out, a passed limit, disabling, deletion, a role change and a new passkey
/// setup link all use it. Attempts still running on the sessions are left, as if the trainee had walked away.
/// </summary>
public static class SessionEnder
{
    public static async Task EndSessionAsync(
        HoldFireDbContext database,
        Guid sessionId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        await EndAsync(database, database.Sessions.Where(session => session.Id == sessionId), now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>
    /// The caller holds <see cref="AccountLock"/>, so no session can start meanwhile and survive, and commits this
    /// together with the change that ends the sessions.
    /// </summary>
    public static Task EndAllAsync(
        HoldFireDbContext database,
        Guid accountId,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        EndAsync(database, database.Sessions.Where(session => session.AccountId == accountId), now, cancellationToken);

    private static async Task EndAsync(
        HoldFireDbContext database,
        IQueryable<Session> sessions,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var ending = await sessions
            .Where(session => session.EndedAt == null)
            .Select(session => session.Id)
            .ToArrayAsync(cancellationToken);

        await database.Sessions
            .Where(session => ending.Contains(session.Id))
            .ExecuteUpdateAsync(update => update.SetProperty(session => session.EndedAt, now), cancellationToken);

        // Locked, so a step running at the same time finishes first instead of making this save lose the race.
        var attempts = await database.Attempts
            .FromSql($"SELECT *, xmin FROM attempts WHERE session_id = ANY ({ending}) FOR NO KEY UPDATE")
            .ToListAsync(cancellationToken);

        foreach (var attempt in attempts.Where(attempt => !AttemptRules.IsTerminal(attempt.State)))
        {
            AttemptRules.Leave(attempt, now);
        }

        await database.SaveChangesAsync(cancellationToken);
    }
}
