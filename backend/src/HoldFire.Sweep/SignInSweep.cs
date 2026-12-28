using HoldFire.Api.Data;
using HoldFire.Api.Features.Sessions;
using HoldFire.Api.Features.SignIn;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HoldFire.Sweep;

public sealed record SignInSweepResult(
    int Sessions,
    int Links,
    int Challenges,
    int Failed);

/// <summary>
/// Deletes sessions, links and passkey challenges that can no longer be used (ADR 0005). A session that passed a limit
/// unnoticed is ended first, since deleting it alone would leave its attempts running. One that cannot be ended is counted
/// and logged by id only, and stays for the next run.
/// </summary>
public static class SignInSweep
{
    public static async Task<SignInSweepResult> RunAsync(
        HoldFireDbContext database,
        DateTimeOffset now,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var expired = await database.Sessions
            .Where(SessionRules.IsExpiredUnnoticed(now))
            .Select(session => session.Id)
            .ToListAsync(cancellationToken);
        var failed = 0;

        foreach (var sessionId in expired)
        {
            try
            {
                await SessionEnder.EndSessionAsync(database, sessionId, now, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failed++;
                logger.LogError(
                    "Sign-in sweep could not end session {SessionId}: {ExceptionType}.",
                    sessionId,
                    exception.GetType().Name);
            }
            finally
            {
                database.ChangeTracker.Clear();
            }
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
                .ExecuteDeleteAsync(cancellationToken),
            failed);
    }
}
