using HoldFire.Api.Data;
using HoldFire.Api.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.Sessions;

/// <summary>What the page needs to pick its screens. A null mode means an admin has yet to choose.</summary>
public sealed record SessionView(
    Guid AccountId,
    string? Name,
    string? Email,
    AccountRole Role,
    SessionMode? Mode,
    bool CanReadReasoning);

/// <summary>Open to every live session, whatever it is for.</summary>
public static class SessionEndpoints
{
    public static IEndpointRouteBuilder MapSessionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup("/session")
            .RequireAuthorization();

        group.MapGet("", GetAsync);
        group.MapPost("/sign-out", SignOutAsync);

        return endpoints;
    }

    private static async Task<Ok<SessionView>> GetAsync(
        HoldFireDbContext database,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var session = httpContext.GetCurrentSession();
        var account = await database.Accounts
            .Where(a => a.Id == session.AccountId)
            .Select(a => new { a.Name, a.Email })
            .SingleAsync(cancellationToken);

        return TypedResults.Ok(new SessionView(
            session.AccountId,
            account.Name,
            account.Email,
            session.Role,
            session.Mode,
            session.CanReadReasoning));
    }

    private static async Task<NoContent> SignOutAsync(
        HoldFireDbContext database,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        await SessionEnder.EndSessionAsync(
            database,
            httpContext.GetCurrentSession().SessionId,
            timeProvider.GetUtcNow(),
            cancellationToken);
        await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        return TypedResults.NoContent();
    }
}
