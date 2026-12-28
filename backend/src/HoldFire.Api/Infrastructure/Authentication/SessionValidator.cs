using HoldFire.Api.Data;
using HoldFire.Api.Features.Sessions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Infrastructure.Authentication;

/// <summary>
/// Checks the server-side session behind every cookie, so a session that was ended or has passed a limit (or an account
/// that has been disabled) is refused even if a copy of the cookie is replayed (PRD 0004 6.1).
/// </summary>
public static class SessionValidator
{
    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var httpContext = context.HttpContext;
        var session = await FindLiveAsync(context);

        if (session is null)
        {
            context.RejectPrincipal();
            await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

            return;
        }

        httpContext.Features.Set(new CurrentSession(
            session.Id,
            session.AccountId,
            session.Account.Role,
            session.Account.CanReadReasoning,
            session.Method,
            session.Mode));
    }

    private static async Task<Session?> FindLiveAsync(CookieValidatePrincipalContext context)
    {
        var services = context.HttpContext.RequestServices;
        var cancellationToken = context.HttpContext.RequestAborted;
        var database = services.GetRequiredService<HoldFireDbContext>();
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        var sessionId = context.Principal?.GetSessionId();
        var accountId = context.Principal?.GetAccountId();
        var session = await database.Sessions
            .AsNoTracking()
            .Include(s => s.Account)
            .SingleOrDefaultAsync(
                s => s.Id == sessionId &&
                    s.AccountId == accountId &&
                    s.EndedAt == null &&
                    s.Account.Status == AccountStatus.Active,
                cancellationToken);

        if (session is null)
        {
            return null;
        }

        if (SessionRules.IsExpired(session, now))
        {
            await SessionEnder.EndSessionAsync(database, session.Id, now, cancellationToken);

            return null;
        }

        if (session.LastUsedAt + SessionRules.UseRecordedEvery <= now)
        {
            await database.Sessions
                .Where(s => s.Id == session.Id && s.LastUsedAt < now)
                .ExecuteUpdateAsync(update => update.SetProperty(s => s.LastUsedAt, now), cancellationToken);
        }

        return session;
    }
}
