namespace HoldFire.Api.Features.Audit;

/// <summary>Stored by name, and old entries cannot be changed, so a value is never renamed or removed.</summary>
public enum AuditAction
{
    AccountCreated,
    InvitationSent,
    PasskeySetupLinkIssued,
    PasskeyAdded,
    PasskeyRemoved,
    AccountDisabled,
    AccountEnabled,
    RoleChanged,
    ReasoningPermissionGranted,
    ReasoningPermissionRemoved,
    AccountDeleted,
    ReasoningRead,
}

/// <inheritdoc cref="AuditAction"/>
public enum AuditTargetKind
{
    Account,
    Attempt,
}
