using HoldFire.Api.Data;
using HoldFire.Api.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace HoldFire.Api.Features.Sessions;

public static class SessionStarter
{
    /// <summary>The caller holds the account lock, saves and commits, and only then gives the browser its cookie.</summary>
    public static Session Add(
        HoldFireDbContext database,
        Account account,
        SignInMethod method,
        DateTimeOffset now) =>
        database.Sessions
            .Add(new Session
            {
                Id = Guid.CreateVersion7(now),
                AccountId = account.Id,
                Account = account,
                Method = method,
                Mode = account.Role == AccountRole.Trainee ? SessionMode.Trainee : null,
                CreatedAt = now,
                LastUsedAt = now,
            })
            .Entity;

    public static Task SendCookieAsync(
        HttpContext httpContext,
        Session session) =>
        httpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            SessionClaims.CreatePrincipal(session.AccountId, session.Id, CookieAuthenticationDefaults.AuthenticationScheme));
}
