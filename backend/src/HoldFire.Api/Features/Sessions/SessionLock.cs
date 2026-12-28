using HoldFire.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.Sessions;

public static class SessionLock
{
    /// <summary>
    /// False when the session has ended since the request was let in. Otherwise the session cannot end until the
    /// caller's transaction does, so <see cref="SessionEnder"/> sees every attempt started on it.
    /// </summary>
    public static async Task<bool> TryHoldSessionAsync(
        this HoldFireDbContext database,
        Guid? sessionId,
        CancellationToken cancellationToken)
    {
        // Only FOR SHARE or stronger waits for the update that ends a session; the lock a foreign key takes does not.
        var session = await database.Sessions
            .FromSql($"SELECT * FROM sessions WHERE id = {sessionId} FOR SHARE")
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);

        return session is { EndedAt: null };
    }
}
