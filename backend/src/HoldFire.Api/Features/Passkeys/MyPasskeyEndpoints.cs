using HoldFire.Api.Data;
using HoldFire.Api.Features.Accounts;
using HoldFire.Api.Features.Audit;
using HoldFire.Api.Infrastructure.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.Passkeys;

public sealed record PasskeyView(
    Guid Id,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastUsedAt);

/// <summary>
/// The user's own passkeys. An admin account's can be reached only in an admin session, so the longer trainee session
/// cannot be used to gain admin access (ADR 0005).
/// </summary>
public static class MyPasskeyEndpoints
{
    public static IEndpointRouteBuilder MapMyPasskeyEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup("/me/passkeys")
            .RequireAuthorization(AccessPolicies.OwnPasskeys);

        group.MapGet("", ListAsync);
        group.MapPost("/options", BeginAsync);
        group.MapPost("", AddAsync);
        group.MapDelete("/{id:guid}", RemoveAsync);

        return endpoints;
    }

    private static async Task<Ok<List<PasskeyView>>> ListAsync(
        HoldFireDbContext database,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var accountId = httpContext.GetCurrentSession().AccountId;
        var passkeys = await database.Passkeys
            .Where(passkey => passkey.AccountId == accountId)
            .OrderBy(passkey => passkey.CreatedAt)
            .Select(passkey => new PasskeyView(passkey.Id, passkey.CreatedAt, passkey.LastUsedAt))
            .ToListAsync(cancellationToken);

        return TypedResults.Ok(passkeys);
    }

    private static async Task<Results<Ok<PasskeyPrompt>, ProblemHttpResult>> BeginAsync(
        HoldFireDbContext database,
        PasskeyCeremonies ceremonies,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var accountId = httpContext.GetCurrentSession().AccountId;

        if (!PasskeyRules.CanAdd(await CountAsync(database, accountId, cancellationToken)))
        {
            return PasskeyProblems.TooMany();
        }

        var account = await database.Accounts
            .AsNoTracking()
            .SingleAsync(a => a.Id == accountId, cancellationToken);

        return TypedResults.Ok(await ceremonies.BeginRegistrationAsync(account, httpContext, cancellationToken));
    }

    private static async Task<Results<NoContent, UnauthorizedHttpResult, ProblemHttpResult>> AddAsync(
        PasskeyAnswer answer,
        HoldFireDbContext database,
        PasskeyCeremonies ceremonies,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var session = httpContext.GetCurrentSession();
        var accountId = session.AccountId;

        if (await ceremonies.CompleteRegistrationAsync(answer, accountId, httpContext, cancellationToken) is not { } passkey)
        {
            return PasskeyProblems.NotAccepted();
        }

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        var account = await database.LockAccountAsync(accountId, cancellationToken);

        // What this request waited for may have ended its session and removed the account's passkeys, and a new one must not outlive that (ADR 0005).
        if (account is null || !await database.Sessions.AnyAsync(s => s.Id == session.SessionId && s.EndedAt == null, cancellationToken))
        {
            return TypedResults.Unauthorized();
        }

        if (!PasskeyRules.CanAdd(await CountAsync(database, accountId, cancellationToken)))
        {
            return PasskeyProblems.TooMany();
        }

        Add(database, account, passkey, timeProvider.GetUtcNow());
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return TypedResults.NoContent();
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> RemoveAsync(
        Guid id,
        HoldFireDbContext database,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var accountId = httpContext.GetCurrentSession().AccountId;

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        var account = await database.LockAccountAsync(accountId, cancellationToken);
        var passkey = await database.Passkeys.SingleOrDefaultAsync(p => p.Id == id && p.AccountId == accountId, cancellationToken);

        if (account is null || passkey is null)
        {
            return TypedResults.NotFound();
        }

        if (!PasskeyRules.CanRemove(account.Role, await CountAsync(database, accountId, cancellationToken)))
        {
            return PasskeyProblems.LastOne();
        }

        database.Passkeys.Remove(passkey);

        if (account.Role != AccountRole.Trainee)
        {
            AuditLog.Record(database, accountId, AuditAction.PasskeyRemoved, accountId, timeProvider.GetUtcNow());
        }

        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return TypedResults.NoContent();
    }

    /// <summary>A trainee's own passkeys are not an admin action, so only an admin account's go in the audit log.</summary>
    public static void Add(
        HoldFireDbContext database,
        Account account,
        Passkey passkey,
        DateTimeOffset now)
    {
        passkey.Id = Guid.CreateVersion7(now);
        passkey.AccountId = account.Id;
        passkey.CreatedAt = now;
        database.Passkeys.Add(passkey);

        if (account.Role != AccountRole.Trainee)
        {
            AuditLog.Record(database, account.Id, AuditAction.PasskeyAdded, account.Id, now);
        }
    }

    private static Task<int> CountAsync(
        HoldFireDbContext database,
        Guid accountId,
        CancellationToken cancellationToken) =>
        database.Passkeys.CountAsync(passkey => passkey.AccountId == accountId, cancellationToken);
}
