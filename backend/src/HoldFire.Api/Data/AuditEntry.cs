using HoldFire.Api.Features.Audit;

namespace HoldFire.Api.Data;

/// <summary>
/// One admin action. The database refuses to change or delete a row (ADR 0007). Accounts and attempts are named by ID
/// with no foreign key, so an entry outlives the account it is about and holds nothing that identifies a trainee.
/// </summary>
public class AuditEntry
{
    public Guid Id { get; set; }

    public DateTimeOffset At { get; set; }

    /// <summary>Null when the action was done straight in the database, by the operator script.</summary>
    public Guid? ActorAccountId { get; set; }

    public AuditAction Action { get; set; }

    public AuditTargetKind TargetKind { get; set; }

    public Guid TargetId { get; set; }

    /// <summary>The role given, for the actions that give one.</summary>
    public AccountRole? Role { get; set; }

    /// <summary>Why reasoning text was read, in the admin's words.</summary>
    public string? Reason { get; set; }
}
