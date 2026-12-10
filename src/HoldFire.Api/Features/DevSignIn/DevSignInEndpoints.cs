using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.DevSignIn;

public sealed record DevSignInRequest(Guid? AccountId);

public sealed record DevSignInResponse(Guid AccountId);

/// <summary>
/// Throwaway sign-in for the run and grading slice (PRD 0004). It creates real account rows, so stored attempts
/// survive its removal when PRD 0002's sign-in lands (0002 13.7). Mapped only in the Development environment.
/// </summary>
public static class DevSignInEndpoints
{
    public static IEndpointRouteBuilder MapDevSignInEndpoints(this IEndpointRouteBuilder endpoints, IHostEnvironment environment)
    {
        if (!environment.IsDevelopment())
        {
            return endpoints;
        }

        var group = endpoints.MapGroup("/dev");

        group.MapPost("/sign-in", SignInAsync);
        group
            .MapPost("/sign-out", SignOutAsync)
            .RequireAuthorization();

        return endpoints;
    }

    private static async Task<Results<Ok<DevSignInResponse>, NotFound, ForbidHttpResult>> SignInAsync(
        DevSignInRequest request,
        HoldFireDbContext database,
        TimeProvider timeProvider,
        HttpContext httpContext)
    {
        var now = timeProvider.GetUtcNow();
        var account = request.AccountId is { } accountId
            ? await database.Accounts.FindAsync(accountId)
            : null;

        if (request.AccountId is not null && account is null)
        {
            return TypedResults.NotFound();
        }

        if (account is { Status: not AccountStatus.Active })
        {
            return TypedResults.Forbid();
        }

        account ??= database.Accounts
            .Add(new Account { Id = Guid.CreateVersion7(now), Status = AccountStatus.Active, CreatedAt = now })
            .Entity;

        var session = database.Sessions
            .Add(new Session { Id = Guid.CreateVersion7(now), AccountId = account.Id, CreatedAt = now })
            .Entity;

        await database.SaveChangesAsync();

        var principal = SessionClaims.CreatePrincipal(account.Id, session.Id, CookieAuthenticationDefaults.AuthenticationScheme);

        await httpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);

        return TypedResults.Ok(new DevSignInResponse(account.Id));
    }

    /// <summary>Ends the session on the server, and with it any attempt still running on it (PRD 0004 6.1).</summary>
    private static async Task<NoContent> SignOutAsync(
        HoldFireDbContext database,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var sessionId = httpContext.User.GetSessionId();
        var now = timeProvider.GetUtcNow();

        await database.Sessions
            .Where(session => session.Id == sessionId && session.EndedAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(session => session.EndedAt, now), cancellationToken);

        var running = await database.Attempts
            .Where(attempt => attempt.SessionId == sessionId && !AttemptRules.TerminalStates.Contains(attempt.State))
            .Select(attempt => attempt.Id)
            .ToListAsync(cancellationToken);

        foreach (var attemptId in running)
        {
            await AttemptStepRunner.RunAsync(
                database,
                database.Attempts.Where(attempt => attempt.Id == attemptId),
                attempt => AttemptRules.Leave(attempt, now),
                cancellationToken);
        }

        await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        return TypedResults.NoContent();
    }
}
