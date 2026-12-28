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
    bool CanReadReasoning)
{
    public static SessionView From(Session session)
    {
        var current = CurrentSession.From(session);

        return new SessionView(
            current.AccountId,
            session.Account.Name,
            session.Account.Email,
            current.Role,
            current.Mode,
            current.CanReadReasoning);
    }
}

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
        var sessionId = httpContext.GetCurrentSession().SessionId;
        var session = await database.Sessions
            .AsNoTracking()
            .Include(s => s.Account)
            .SingleAsync(s => s.Id == sessionId, cancellationToken);

        return TypedResults.Ok(SessionView.From(session));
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
