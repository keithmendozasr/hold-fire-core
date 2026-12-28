using HoldFire.Api.Data;
using HoldFire.Api.Features.Audit;
using Microsoft.AspNetCore.Http.HttpResults;

namespace HoldFire.Api.Features.Admin;

/// <summary><paramref name="ActorEmail"/> is looked up when the log is read. It is null for the operator script and for an account deleted since.</summary>
public sealed record AuditEntryView(
    Guid Id,
    DateTimeOffset At,
    Guid? ActorAccountId,
    string? ActorEmail,
    AuditAction Action,
    AuditTargetKind TargetKind,
    Guid TargetId,
    AccountRole? Role,
    string? Reason);

/// <summary>Reading only: no API changes or deletes an entry (PRD 0002 19.3).</summary>
public static class AuditLogEndpoints
{
    public static RouteGroupBuilder MapAuditLog(this RouteGroupBuilder admin)
    {
        admin.MapGet("/audit-log", ListAsync);

        return admin;
    }

    private static async Task<Ok<Page<AuditEntryView>>> ListAsync(
        int? page,
        HoldFireDbContext database,
        CancellationToken cancellationToken)
    {
        var entries = database.AuditEntries
            .OrderByDescending(entry => entry.At)
            .ThenByDescending(entry => entry.Id)
            .Select(entry => new AuditEntryView(
                entry.Id,
                entry.At,
                entry.ActorAccountId,
                database.Accounts
                    .Where(account => account.Id == entry.ActorAccountId)
                    .Select(account => account.Email)
                    .SingleOrDefault(),
                entry.Action,
                entry.TargetKind,
                entry.TargetId,
                entry.Role,
                entry.Reason));

        return TypedResults.Ok(await entries.ToPageAsync(page, cancellationToken));
    }
}
