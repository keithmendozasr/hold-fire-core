using HoldFire.Api.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Infrastructure.Authentication;

/// <summary>
/// Checks the server-side session behind every cookie, so a session ended by sign-out (or an account that has been
/// disabled) is refused even if a copy of the cookie is replayed (PRD 0004 6.1).
/// </summary>
public static class SessionValidator
{
    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var sessionId = context.Principal?.GetSessionId();
        var database = context.HttpContext.RequestServices.GetRequiredService<HoldFireDbContext>();
        var isLive = sessionId is not null && await database.Sessions
            .AnyAsync(session => session.Id == sessionId
                && session.EndedAt == null
                && session.Account.Status == AccountStatus.Active);

        if (!isLive)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
    }
}
