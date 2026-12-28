using System.Linq.Expressions;
using HoldFire.Api.Data;
using HoldFire.Api.Infrastructure.Tokens;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.SignIn;

/// <summary>Makes and uses up links. The caller holds the account lock and commits, and sends the link only after that.</summary>
public static class AccountLinks
{
    public const int MaxPerHour = 5;

    private static readonly TimeSpan LimitPeriod = TimeSpan.FromHours(1);

    public static TimeSpan LifetimeOf(
        LinkPurpose purpose,
        AccountRole role) =>
        purpose switch
        {
            LinkPurpose.Invitation when role == AccountRole.Trainee => TimeSpan.FromHours(48),
            LinkPurpose.Invitation or LinkPurpose.PasskeySetup => TimeSpan.FromMinutes(30),
            LinkPurpose.SignIn => TimeSpan.FromMinutes(10),
            _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, null),
        };

    /// <summary>Returns the token, which exists nowhere else, or null when the account has had its links for this hour.</summary>
    public static async Task<string?> TryIssueAsync(
        HoldFireDbContext database,
        Account account,
        LinkPurpose purpose,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var anHourAgo = now - LimitPeriod;
        var recent = await database.AccountLinks.CountAsync(
            link => link.AccountId == account.Id && link.CreatedAt > anHourAgo,
            cancellationToken);

        if (recent >= MaxPerHour)
        {
            return null;
        }

        await CancelAllAsync(database, account.Id, now, cancellationToken);

        var (token, hash) = SecretTokens.Create();

        database.AccountLinks.Add(new AccountLink
        {
            Id = Guid.CreateVersion7(now),
            AccountId = account.Id,
            Purpose = purpose,
            TokenHash = hash,
            CreatedAt = now,
            ExpiresAt = now + LifetimeOf(purpose, account.Role),
        });
        await database.SaveChangesAsync(cancellationToken);

        return token;
    }

    public static Task CancelAllAsync(
        HoldFireDbContext database,
        Guid accountId,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        database.AccountLinks
            .Where(link => link.AccountId == accountId && link.UsedAt == null && link.CancelledAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(link => link.CancelledAt, now), cancellationToken);

    /// <summary>
    /// The link as it is now, without using it up. Null when it does not exist, was used or cancelled, or has expired:
    /// the caller tells the user the same thing for each.
    /// </summary>
    public static async Task<AccountLink?> FindUsableAsync(
        HoldFireDbContext database,
        string? token,
        LinkPurpose[] purposes,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(token))
        {
            return null;
        }

        var hash = SecretTokens.Hash(token);

        return await Usable(database, now)
            .AsNoTracking()
            .SingleOrDefaultAsync(link => link.TokenHash == hash && purposes.Contains(link.Purpose), cancellationToken);
    }

    /// <summary>One conditional update, so of two uses at the same moment only one gets true.</summary>
    public static async Task<bool> TryUseAsync(
        HoldFireDbContext database,
        Guid linkId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var used = await Usable(database, now)
            .Where(link => link.Id == linkId)
            .ExecuteUpdateAsync(update => update.SetProperty(link => link.UsedAt, now), cancellationToken);

        return used == 1;
    }

    /// <summary>Of no more use, not even to the hourly limit.</summary>
    public static Expression<Func<AccountLink, bool>> IsSpent(DateTimeOffset now)
    {
        var anHourAgo = now - LimitPeriod;

        return link =>
            link.CreatedAt <= anHourAgo &&
            (link.UsedAt != null || link.CancelledAt != null || link.ExpiresAt <= now);
    }

    private static IQueryable<AccountLink> Usable(
        HoldFireDbContext database,
        DateTimeOffset now) =>
        database.AccountLinks.Where(link => link.UsedAt == null && link.CancelledAt == null && link.ExpiresAt > now);
}
