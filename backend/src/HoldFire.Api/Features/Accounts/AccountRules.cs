using HoldFire.Api.Data;

namespace HoldFire.Api.Features.Accounts;

/// <summary>
/// Which changes to an account are allowed (PRD 0002 13.5, 14.1, 14.6, 15.3 to 15.7, 17.2 to 17.4). Each check returns null when
/// the change may go ahead. The caller makes the change and holds the locks that keep the facts true meanwhile.
/// </summary>
public static class AccountRules
{
    /// <summary>
    /// Whether this admin may change this account at all. Nobody changes their own, so an admin cannot lock themselves
    /// out or raise their own access.
    /// </summary>
    public static AccountRefusal? CheckActor(
        Guid actorId,
        AccountRole actorRole,
        Account target)
    {
        if (actorId == target.Id)
        {
            return AccountRefusal.OwnAccount;
        }

        return CheckRole(actorRole, target.Role);
    }

    public static AccountRefusal? CheckCreate(
        AccountRole actorRole,
        AccountRole role,
        string? normalizedEmail)
    {
        if (CheckRole(actorRole, role) is { } refusal)
        {
            return refusal;
        }

        return normalizedEmail is null ? AccountRefusal.EmailNotValid : CheckAddress(role, normalizedEmail);
    }

    public static AccountRefusal? CheckDisable(
        Account account,
        int activeSuperAdmins) =>
        account.Status == AccountStatus.Disabled
            ? AccountRefusal.NothingToChange
            : CheckLastSuperAdmin(account, activeSuperAdmins);

    public static AccountRefusal? CheckEnable(Account account) =>
        account.Status == AccountStatus.Active ? AccountRefusal.NothingToChange : null;

    /// <summary>A role that needs a new passkey sends a link, which a disabled account could not use.</summary>
    public static AccountRefusal? CheckRoleChange(
        Account account,
        AccountRole role,
        int activeSuperAdmins)
    {
        if (account.Role == role)
        {
            return AccountRefusal.NothingToChange;
        }

        if (NeedsNewPasskey(account.Role, role) && account.Status == AccountStatus.Disabled)
        {
            return AccountRefusal.AccountDisabled;
        }

        if (NeedsNewPasskey(account.Role, role) && account.DeletionRequestedAt is not null)
        {
            return AccountRefusal.DeletionPending;
        }

        return CheckAddress(role, account.Email) ?? CheckLastSuperAdmin(account, activeSuperAdmins);
    }

    /// <summary>A trainee's passkey was registered with only an emailed link, so it must never open an admin account (ADR 0005).</summary>
    public static bool NeedsNewPasskey(
        AccountRole from,
        AccountRole to) =>
        from == AccountRole.Trainee && to != AccountRole.Trainee;

    /// <summary>A new role cancels the account's links, so someone who still depends on one to get in needs another.</summary>
    public static bool NeedsNewLink(
        Account account,
        AccountRole to,
        bool hasPasskey) =>
        NeedsNewPasskey(account.Role, to) ||
        (account.Status == AccountStatus.Active && (account.SetUpAt is null || (to != AccountRole.Trainee && !hasPasskey)));

    public static AccountRefusal? CheckInvitation(Account account)
    {
        if (account.SetUpAt is not null)
        {
            return AccountRefusal.AlreadySetUp;
        }

        return CheckCanUseLink(account);
    }

    public static AccountRefusal? CheckPasskeySetup(Account account)
    {
        if (account.Role == AccountRole.Trainee)
        {
            return AccountRefusal.NotAnAdmin;
        }

        return account.SetUpAt is null ? AccountRefusal.NotSetUp : CheckCanUseLink(account);
    }

    /// <summary>A super-admin always has the permission, so there is nothing to grant or remove (15.4).</summary>
    public static AccountRefusal? CheckReasoningPermission(
        Account account,
        bool granted)
    {
        if (account.Role != AccountRole.Admin)
        {
            return AccountRefusal.NotAnAdmin;
        }

        return account.CanReadReasoning == granted ? AccountRefusal.NothingToChange : null;
    }

    public static bool CanRequestDeletion(Account account) =>
        account is { Role: AccountRole.Trainee, Status: AccountStatus.Active, DeletionRequestedAt: null };

    public static bool CanWithdrawDeletion(Account account) =>
        account is { Role: AccountRole.Trainee, Status: AccountStatus.Active, DeletionRequestedAt: not null };

    /// <summary>A disabled account keeps its request, so it can still be deleted.</summary>
    public static AccountRefusal? CheckDeletion(
        Account account,
        int activeSuperAdmins) =>
        account is { Role: AccountRole.Trainee, DeletionRequestedAt: null }
            ? AccountRefusal.DeletionNotRequested
            : CheckLastSuperAdmin(account, activeSuperAdmins);

    private static AccountRefusal? CheckRole(
        AccountRole actorRole,
        AccountRole role) =>
        role == AccountRole.Trainee || actorRole == AccountRole.SuperAdmin ? null : AccountRefusal.NotAllowed;

    private static AccountRefusal? CheckAddress(
        AccountRole role,
        string? email) =>
        role == AccountRole.Trainee || EmailAddresses.IsAdminAddress(email) ? null : AccountRefusal.AdminAddressRequired;

    private static AccountRefusal? CheckLastSuperAdmin(
        Account account,
        int activeSuperAdmins) =>
        account is { Role: AccountRole.SuperAdmin, Status: AccountStatus.Active } && activeSuperAdmins <= 1
            ? AccountRefusal.LastSuperAdmin
            : null;

    private static AccountRefusal? CheckCanUseLink(Account account) =>
        account.Status == AccountStatus.Disabled ? AccountRefusal.AccountDisabled : null;
}
