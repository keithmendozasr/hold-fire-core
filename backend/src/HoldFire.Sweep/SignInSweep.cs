using HoldFire.Api.Data;
using HoldFire.Api.Features.Sessions;
using HoldFire.Api.Features.SignIn;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Sweep;

public sealed record SignInSweepResult(
    int Sessions,
    int Links,
    int Challenges);

/// <summary>Deletes sessions, links and passkey challenges that can no longer be used (ADR 0005).</summary>
public static class SignInSweep
{
    public static async Task<SignInSweepResult> RunAsync(
        HoldFireDbContext database,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        new(
            await database.Sessions
                .Where(SessionRules.IsOver(now))
                .ExecuteDeleteAsync(cancellationToken),
            await database.AccountLinks
                .Where(AccountLinks.IsSpent(now))
                .ExecuteDeleteAsync(cancellationToken),
            await database.PasskeyChallenges
                .Where(challenge => challenge.ExpiresAt <= now)
                .ExecuteDeleteAsync(cancellationToken));
}
