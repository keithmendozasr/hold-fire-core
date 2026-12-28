using HoldFire.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.Accounts;

/// <summary>
/// Starting a session and changing an account take this lock first, so a session cannot start on an account that is
/// being disabled, deleted or given another role. It lasts until the caller's transaction ends.
/// </summary>
public static class AccountLock
{
    public static Task<Account?> LockAccountAsync(
        this HoldFireDbContext database,
        Guid accountId,
        CancellationToken cancellationToken) =>
        database.Accounts
            .FromSql($"SELECT * FROM accounts WHERE id = {accountId} FOR NO KEY UPDATE")
            .SingleOrDefaultAsync(cancellationToken);
}
