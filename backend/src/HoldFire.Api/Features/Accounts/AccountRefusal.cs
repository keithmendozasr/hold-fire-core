namespace HoldFire.Api.Features.Accounts;

/// <summary>Why an account was not changed. The web app shows a message for each (web/src/api/admin.ts).</summary>
public enum AccountRefusal
{
    NotFound,

    /// <summary>Only a super-admin may do this to an admin account.</summary>
    NotAllowed,

    OwnAccount,

    LastSuperAdmin,

    EmailNotValid,

    EmailInUse,

    /// <summary>An admin account must have an address Hold Fire controls (PRD 0002 15.7).</summary>
    AdminAddressRequired,

    NothingToChange,

    AccountDisabled,

    /// <summary>The user already used their invitation, so there is none to send again.</summary>
    AlreadySetUp,

    /// <summary>The user has not used their invitation yet, so that is what to send.</summary>
    NotSetUp,

    NotAnAdmin,

    TooManyLinks,

    /// <summary>A trainee's account is deleted only when they have asked for it.</summary>
    DeletionNotRequested,

    /// <summary>An admin account cannot withdraw a request, so the role waits until it is settled.</summary>
    DeletionPending,
}
