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

public sealed record ChooseModeRequest(SessionMode? Mode);

/// <summary>Open to every live session, whatever it is for.</summary>
public static class SessionEndpoints
{
    public static IEndpointRouteBuilder MapSessionEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup("/session")
            .RequireAuthorization();

        group.MapGet("", GetAsync);
        group.MapPost("/mode", ChooseModeAsync);
        group.MapPost("/sign-out", SignOutAsync);

        return endpoints;
    }

    private static async Task<Ok<SessionView>> GetAsync(
        HoldFireDbContext database,
        HttpContext httpContext,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await LoadAsync(database, httpContext, cancellationToken));

    /// <summary>Only a session that has no mode yet takes one, so the choice can never be changed. A trainee's session always has one.</summary>
    private static async Task<Results<Ok<SessionView>, ProblemHttpResult>> ChooseModeAsync(
        ChooseModeRequest request,
        HoldFireDbContext database,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (request.Mode is not { } mode)
        {
            return Refused(StatusCodes.Status400BadRequest, "MissingField", "The mode is required.");
        }

        var sessionId = httpContext.GetCurrentSession().SessionId;
        var chosen = await database.Sessions
            .Where(session => session.Id == sessionId && session.Mode == null)
            .ExecuteUpdateAsync(update => update.SetProperty(session => session.Mode, mode), cancellationToken);

        return chosen == 1
            ? TypedResults.Ok(await LoadAsync(database, httpContext, cancellationToken))
            : Refused(StatusCodes.Status409Conflict, "ModeAlreadyChosen", "Sign out and sign in again to switch.");
    }

    private static async Task<SessionView> LoadAsync(
        HoldFireDbContext database,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var sessionId = httpContext.GetCurrentSession().SessionId;
        var session = await database.Sessions
            .AsNoTracking()
            .Include(s => s.Account)
            .SingleAsync(s => s.Id == sessionId, cancellationToken);

        return SessionView.From(session);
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

    private static ProblemHttpResult Refused(
        int status,
        string code,
        string title) =>
        TypedResults.Problem(
            statusCode: status,
            title: title,
            extensions: new Dictionary<string, object?> { ["code"] = code });
}
