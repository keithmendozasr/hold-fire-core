using HoldFire.Api.Data;
using HoldFire.Api.Features.Accounts;
using HoldFire.Api.Features.Sessions;
using HoldFire.Api.Infrastructure.ClientAddress;
using HoldFire.Api.Infrastructure.Email;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace HoldFire.Api.Features.SignIn;

public sealed record LinkRequest(string? Email);

public sealed record LinkSignInRequest(string? Token);

public sealed record AcceptInvitationRequest(
    string? Token,
    string? Name);

/// <summary>Sign-in with an emailed link, for trainees only (PRD 0002 13.4, 13.9).</summary>
public static class SignInEndpoints
{
    public static IEndpointRouteBuilder MapSignInEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints
            .MapPost("/sign-in/links", RequestLinkAsync)
            .AllowAnonymous()
            .RequireRateLimiting(ClientAddressExtensions.LinkRequestLimit);

        endpoints
            .MapPost("/sign-in/link", UseLinkAsync)
            .AllowAnonymous()
            .RequireRateLimiting(ClientAddressExtensions.SignInLimit);

        endpoints
            .MapPost("/invitations/accept", AcceptInvitationAsync)
            .AllowAnonymous()
            .RequireRateLimiting(ClientAddressExtensions.SignInLimit);

        return endpoints;
    }

    /// <summary>
    /// Always gives the same answer after the same time, so neither says whether the address has an account (PRD 0002
    /// 13.6). The work is cut off at that time and never waited for beyond it.
    /// </summary>
    private static async Task<Accepted> RequestLinkAsync(
        LinkRequest request,
        IServiceScopeFactory scopes,
        IOptions<EmailOptions> options)
    {
        var timeLimit = options.Value.TimeLimit;
        var answerTime = Task.Delay(timeLimit);

        if (EmailAddresses.Normalize(request.Email) is { } email)
        {
            _ = HandleAsync(scopes, email, timeLimit);
        }

        await answerTime;

        return TypedResults.Accepted((string?)null);
    }

    private static async Task HandleAsync(
        IServiceScopeFactory scopes,
        string email,
        TimeSpan timeLimit)
    {
        await using var scope = scopes.CreateAsyncScope();
        using var limit = new CancellationTokenSource(timeLimit);

        try
        {
            await scope.ServiceProvider
                .GetRequiredService<LinkRequestHandler>()
                .HandleAsync(email, limit.Token);
        }
        catch (Exception exception)
        {
            // Never the exception itself: a database error can quote the address.
            scope.ServiceProvider
                .GetRequiredService<ILogger<LinkRequestHandler>>()
                .LogError("A request for a sign-in link failed: {ExceptionType}.", exception.GetType().Name);
        }
    }

    private static Task<Results<Ok<SessionView>, ProblemHttpResult>> UseLinkAsync(
        LinkSignInRequest request,
        HoldFireDbContext database,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken) =>
        SignInAsync(
            request.Token,
            LinkPurpose.SignIn,
            (_, _) => { },
            database,
            timeProvider,
            httpContext,
            cancellationToken);

    private static async Task<Results<Ok<SessionView>, ProblemHttpResult>> AcceptInvitationAsync(
        AcceptInvitationRequest request,
        HoldFireDbContext database,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (AccountNames.Normalize(request.Name) is not { } name)
        {
            return SignInProblems.NameNotValid();
        }

        return await SignInAsync(
            request.Token,
            LinkPurpose.Invitation,
            (account, now) =>
            {
                account.Name = name;
                account.SetUpAt = now;
            },
            database,
            timeProvider,
            httpContext,
            cancellationToken);
    }

    private static async Task<Results<Ok<SessionView>, ProblemHttpResult>> SignInAsync(
        string? token,
        LinkPurpose purpose,
        Action<Account, DateTimeOffset> setUp,
        HoldFireDbContext database,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        if (await AccountLinks.FindUsableAsync(database, token, [purpose], now, cancellationToken) is not { } link)
        {
            return SignInProblems.LinkNotValid();
        }

        var account = await database.LockAccountAsync(link.AccountId, cancellationToken);

        if (account is not { Status: AccountStatus.Active, Role: AccountRole.Trainee } ||
            !await AccountLinks.TryUseAsync(database, link.Id, now, cancellationToken))
        {
            return SignInProblems.LinkNotValid();
        }

        setUp(account, now);

        var session = SessionStarter.Add(database, account, SignInMethod.Link, now);

        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await SessionStarter.SendCookieAsync(httpContext, session);

        return TypedResults.Ok(SessionView.From(session));
    }
}
