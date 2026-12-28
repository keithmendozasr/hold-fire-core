using HoldFire.Api.Data;
using HoldFire.Api.Features.Accounts;
using HoldFire.Api.Features.Audit;
using HoldFire.Api.Features.Sessions;
using HoldFire.Api.Features.SignIn;
using HoldFire.Api.Infrastructure.Email;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.Admin;

/// <summary>
/// <paramref name="EmailSent"/> is null when the change sends no email. When it is false the change was still made, and
/// the admin can send the email again.
/// </summary>
public sealed record AccountChange(
    Guid AccountId,
    AccountRefusal? Refusal = null,
    bool? EmailSent = null);

/// <summary>
/// Every change an admin makes to an account. Each is saved with its audit entry, and any email goes out only after
/// that, so a link never reaches someone before it works.
/// </summary>
public sealed partial class AccountAdministration(
    HoldFireDbContext database,
    LinkAddresses addresses,
    AccountEmails emails,
    Mailer mailer,
    TimeProvider timeProvider,
    ILogger<AccountAdministration> logger)
{
    /// <summary>
    /// One change at a time. Without it two super-admins could disable each other at the same moment, each seeing the
    /// other as the one who is left (PRD 0002 15.5).
    /// </summary>
    private const long AdministrationLock = 0x484F4C4446495245;

    public async Task<AccountChange> CreateAsync(
        Guid actorSessionId,
        string? email,
        AccountRole role,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        if (await LockAndFindActorAsync(actorSessionId, cancellationToken) is not { } actor)
        {
            return new AccountChange(Guid.Empty, AccountRefusal.NotAllowed);
        }

        var address = EmailAddresses.Normalize(email);

        if (AccountRules.CheckCreate(actor.Role, role, address) is { } refusal)
        {
            return new AccountChange(Guid.Empty, refusal);
        }

        if (await database.Accounts.AnyAsync(existing => existing.Email == address, cancellationToken))
        {
            return new AccountChange(Guid.Empty, AccountRefusal.EmailInUse);
        }

        var now = timeProvider.GetUtcNow();
        var account = new Account
        {
            Id = Guid.CreateVersion7(now),
            Email = address,
            Role = role,
            Status = AccountStatus.Active,
            CreatedAt = now,
        };

        database.Accounts.Add(account);
        AuditLog.Record(database, actor.Id, AuditAction.AccountCreated, account.Id, now, role);
        await database.SaveChangesAsync(cancellationToken);

        var link = await IssueLinkAsync(account, LinkPurpose.Invitation, now, cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return await SendAsync(account.Id, link.Message);
    }

    public Task<AccountChange> ResendInvitationAsync(
        Guid actorSessionId,
        Guid accountId,
        CancellationToken cancellationToken) =>
        ChangeAsync(
            actorSessionId,
            accountId,
            async (account, actor, now) =>
            {
                if (AccountRules.CheckInvitation(account) is { } refusal)
                {
                    return refusal;
                }

                AuditLog.Record(database, actor.Id, AuditAction.InvitationSent, account.Id, now);

                return await IssueLinkAsync(account, LinkPurpose.Invitation, now, cancellationToken);
            },
            cancellationToken);

    public Task<AccountChange> IssuePasskeySetupLinkAsync(
        Guid actorSessionId,
        Guid accountId,
        CancellationToken cancellationToken) =>
        ChangeAsync(
            actorSessionId,
            accountId,
            async (account, actor, now) =>
            {
                if (AccountRules.CheckPasskeySetup(account) is { } refusal)
                {
                    return refusal;
                }

                AuditLog.Record(database, actor.Id, AuditAction.PasskeySetupLinkIssued, account.Id, now);

                return await IssueLinkAsync(account, LinkPurpose.PasskeySetup, now, cancellationToken);
            },
            cancellationToken);

    public Task<AccountChange> DisableAsync(
        Guid actorSessionId,
        Guid accountId,
        CancellationToken cancellationToken) =>
        ChangeAsync(
            actorSessionId,
            accountId,
            async (account, actor, now) =>
            {
                if (AccountRules.CheckDisable(account, await CountActiveSuperAdminsAsync(cancellationToken)) is { } refusal)
                {
                    return refusal;
                }

                account.Status = AccountStatus.Disabled;
                AuditLog.Record(database, actor.Id, AuditAction.AccountDisabled, account.Id, now);
                await SessionEnder.EndAllAsync(database, account.Id, now, cancellationToken);
                await AccountLinks.CancelAllAsync(database, account.Id, now, cancellationToken);

                return default;
            },
            cancellationToken);

    public Task<AccountChange> EnableAsync(
        Guid actorSessionId,
        Guid accountId,
        CancellationToken cancellationToken) =>
        ChangeAsync(
            actorSessionId,
            accountId,
            (account, actor, now) =>
            {
                if (AccountRules.CheckEnable(account) is { } refusal)
                {
                    return Task.FromResult<Step>(refusal);
                }

                account.Status = AccountStatus.Active;
                AuditLog.Record(database, actor.Id, AuditAction.AccountEnabled, account.Id, now);

                return Task.FromResult<Step>(default);
            },
            cancellationToken);

    public Task<AccountChange> ChangeRoleAsync(
        Guid actorSessionId,
        Guid accountId,
        AccountRole role,
        CancellationToken cancellationToken) =>
        ChangeAsync(
            actorSessionId,
            accountId,
            async (account, actor, now) =>
            {
                if (AccountRules.CheckRoleChange(account, role, await CountActiveSuperAdminsAsync(cancellationToken)) is { } refusal)
                {
                    return refusal;
                }

                var hasPasskey = await database.Passkeys.AnyAsync(passkey => passkey.AccountId == account.Id, cancellationToken);
                var needsLink = AccountRules.NeedsNewLink(account, role, hasPasskey);

                account.Role = role;
                account.CanReadReasoning = false;
                AuditLog.Record(database, actor.Id, AuditAction.RoleChanged, account.Id, now, role);
                await SessionEnder.EndAllAsync(database, account.Id, now, cancellationToken);
                await AccountLinks.CancelAllAsync(database, account.Id, now, cancellationToken);

                if (!needsLink)
                {
                    return default;
                }

                return await IssueLinkAsync(
                    account,
                    account.SetUpAt is null ? LinkPurpose.Invitation : LinkPurpose.PasskeySetup,
                    now,
                    cancellationToken);
            },
            cancellationToken);

    public Task<AccountChange> SetReasoningPermissionAsync(
        Guid actorSessionId,
        Guid accountId,
        bool granted,
        CancellationToken cancellationToken) =>
        ChangeAsync(
            actorSessionId,
            accountId,
            (account, actor, now) =>
            {
                if (AccountRules.CheckReasoningPermission(account, granted) is { } refusal)
                {
                    return Task.FromResult<Step>(refusal);
                }

                var action = granted ? AuditAction.ReasoningPermissionGranted : AuditAction.ReasoningPermissionRemoved;

                account.CanReadReasoning = granted;
                AuditLog.Record(database, actor.Id, action, account.Id, now);

                return Task.FromResult<Step>(default);
            },
            cancellationToken);

    /// <summary>Everything that belongs to the account goes with its row (ADR 0007).</summary>
    public Task<AccountChange> DeleteAsync(
        Guid actorSessionId,
        Guid accountId,
        CancellationToken cancellationToken) =>
        ChangeAsync(
            actorSessionId,
            accountId,
            async (account, actor, now) =>
            {
                if (AccountRules.CheckDeletion(account, await CountActiveSuperAdminsAsync(cancellationToken)) is { } refusal)
                {
                    return refusal;
                }

                AuditLog.Record(database, actor.Id, AuditAction.AccountDeleted, account.Id, now);
                await SessionEnder.EndAllAsync(database, account.Id, now, cancellationToken);
                await AnonymousFigures.KeepAsync(database, account.Id, cancellationToken);
                await database.SaveChangesAsync(cancellationToken);
                await database.Accounts
                    .Where(a => a.Id == account.Id)
                    .ExecuteDeleteAsync(cancellationToken);

                return new Step(null, emails.AccountDeleted(account.Email!), Deleted: true);
            },
            cancellationToken);

    private async Task<AccountChange> ChangeAsync(
        Guid actorSessionId,
        Guid accountId,
        Func<Account, Account, DateTimeOffset, Task<Step>> change,
        CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        if (await LockAndFindActorAsync(actorSessionId, cancellationToken) is not { } actor)
        {
            return new AccountChange(accountId, AccountRefusal.NotAllowed);
        }

        if (await database.LockAccountAsync(accountId, cancellationToken) is not { } account)
        {
            return new AccountChange(accountId, AccountRefusal.NotFound);
        }

        if (AccountRules.CheckActor(actor.Id, actor.Role, account) is { } refusal)
        {
            return new AccountChange(accountId, refusal);
        }

        var step = await change(account, actor, timeProvider.GetUtcNow());

        if (step.Refusal is not null)
        {
            return new AccountChange(accountId, step.Refusal);
        }

        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        if (step.Deleted)
        {
            LogDeletion(accountId);
        }

        return await SendAsync(accountId, step.Message);
    }

    /// <summary>
    /// The request was let in before it waited for the lock, and the change it waited for may have ended this very
    /// session, so the actor is read again. Null when the session has ended.
    /// </summary>
    private async Task<Account?> LockAndFindActorAsync(
        Guid actorSessionId,
        CancellationToken cancellationToken)
    {
        await database.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({AdministrationLock})", cancellationToken);

        return await database.Sessions
            .AsNoTracking()
            .Where(session => session.Id == actorSessionId && session.EndedAt == null)
            .Select(session => session.Account)
            .SingleOrDefaultAsync(cancellationToken);
    }

    /// <summary>A link to an admin account also takes away every passkey and session it had (ADR 0005).</summary>
    private async Task<Step> IssueLinkAsync(
        Account account,
        LinkPurpose purpose,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (account.Role != AccountRole.Trainee)
        {
            await SessionEnder.EndAllAsync(database, account.Id, now, cancellationToken);
            await database.Passkeys
                .Where(passkey => passkey.AccountId == account.Id)
                .ExecuteDeleteAsync(cancellationToken);
        }

        if (await AccountLinks.TryIssueAsync(database, account, purpose, now, cancellationToken) is not { } token)
        {
            return AccountRefusal.TooManyLinks;
        }

        var link = addresses.For(purpose, account.Role, token);
        var lifetime = AccountLinks.LifetimeOf(purpose, account.Role);

        return purpose == LinkPurpose.Invitation
            ? emails.Invitation(account.Email!, link, lifetime)
            : emails.PasskeySetupLink(account.Email!, link, lifetime);
    }

    private Task<int> CountActiveSuperAdminsAsync(CancellationToken cancellationToken) =>
        database.Accounts.CountAsync(
            account => account.Role == AccountRole.SuperAdmin && account.Status == AccountStatus.Active,
            cancellationToken);

    /// <summary>The change is already saved, so the email goes out even if the admin has closed the page.</summary>
    private async Task<AccountChange> SendAsync(
        Guid accountId,
        EmailMessage? message) =>
        new(accountId, EmailSent: message is null ? null : await mailer.TrySendAsync(message, CancellationToken.None));

    /// <summary>After a backup is restored, the operator finds the deletions to carry out again by this event ID (ADR 0007), so do not change it.</summary>
    [LoggerMessage(
        EventId = 2001,
        EventName = "AccountDeleted",
        Level = LogLevel.Information,
        Message = "Account {AccountId} was deleted.")]
    private partial void LogDeletion(Guid accountId);

    /// <summary>How one change went: refused, or made, with the email to send once it is saved.</summary>
    private readonly record struct Step(
        AccountRefusal? Refusal,
        EmailMessage? Message,
        bool Deleted = false)
    {
        public static implicit operator Step(AccountRefusal refusal) => new(refusal, null);

        public static implicit operator Step(EmailMessage message) => new(null, message);
    }
}
