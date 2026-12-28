using HoldFire.Api.Data;

namespace HoldFire.Api.Features.Audit;

/// <summary>Adds entries to the caller's unit of work, so an action and its entry are saved together or not at all (ADR 0007).</summary>
public static class AuditLog
{
    public static void Record(
        HoldFireDbContext database,
        Guid actorAccountId,
        AuditAction action,
        Guid accountId,
        DateTimeOffset now,
        AccountRole? role = null) =>
        database.AuditEntries.Add(new AuditEntry
        {
            Id = Guid.CreateVersion7(now),
            At = now,
            ActorAccountId = actorAccountId,
            Action = action,
            TargetKind = AuditTargetKind.Account,
            TargetId = accountId,
            Role = role,
        });

    public static void RecordReasoningRead(
        HoldFireDbContext database,
        Guid actorAccountId,
        Guid attemptId,
        string reason,
        DateTimeOffset now) =>
        database.AuditEntries.Add(new AuditEntry
        {
            Id = Guid.CreateVersion7(now),
            At = now,
            ActorAccountId = actorAccountId,
            Action = AuditAction.ReasoningRead,
            TargetKind = AuditTargetKind.Attempt,
            TargetId = attemptId,
            Reason = reason,
        });
}
