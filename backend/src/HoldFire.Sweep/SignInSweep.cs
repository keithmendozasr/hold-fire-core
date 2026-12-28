using HoldFire.Api.Data;
using HoldFire.Api.Features.Sessions;
using HoldFire.Api.Features.SignIn;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Sweep;

public sealed record SignInSweepResult(
    int Sessions,
    int Links,
    int Challenges);

/// <summary>
/// Deletes sessions, links and passkey challenges that can no longer be used (ADR 0005). A session that passed a limit
/// unnoticed is ended first, since deleting it alone would leave its attempts running.
/// </summary>
public static class SignInSweep
{
    public static async Task<SignInSweepResult> RunAsync(
        HoldFireDbContext database,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var expired = await database.Sessions
            .Where(SessionRules.IsExpiredUnnoticed(now))
            .Select(session => session.Id)
            .ToListAsync(cancellationToken);

        foreach (var sessionId in expired)
        {
            await SessionEnder.EndSessionAsync(database, sessionId, now, cancellationToken);
            database.ChangeTracker.Clear();
        }

        return new SignInSweepResult(
            await database.Sessions
                .Where(session => session.EndedAt != null)
                .ExecuteDeleteAsync(cancellationToken),
            await database.AccountLinks
                .Where(AccountLinks.IsSpent(now))
                .ExecuteDeleteAsync(cancellationToken),
            await database.PasskeyChallenges
                .Where(challenge => challenge.ExpiresAt <= now)
                .ExecuteDeleteAsync(cancellationToken));
    }
}
