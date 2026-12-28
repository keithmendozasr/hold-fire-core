using HoldFire.Api.Data;
using HoldFire.Api.Features.Accounts;
using HoldFire.Api.Features.Passkeys;
using HoldFire.Api.Features.Sessions;
using HoldFire.Api.Infrastructure.ClientAddress;
using HoldFire.Api.Infrastructure.Passkeys;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.SignIn;

/// <summary>Sign-in with a passkey, for everyone. An admin's session starts with no choice made and opens nothing until they choose.</summary>
public static class PasskeySignInEndpoints
{
    public static IEndpointRouteBuilder MapPasskeySignInEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup("/sign-in/passkey")
            .AllowAnonymous()
            .RequireRateLimiting(ClientAddressExtensions.SignInLimit);

        group.MapPost("/options", BeginAsync);
        group.MapPost("", SignInAsync);

        return endpoints;
    }

    private static async Task<Ok<PasskeyPrompt>> BeginAsync(
        PasskeyCeremonies ceremonies,
        HttpContext httpContext,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await ceremonies.BeginSignInAsync(httpContext, cancellationToken));

    private static async Task<Results<Ok<SessionView>, ProblemHttpResult>> SignInAsync(
        PasskeyAnswer answer,
        HoldFireDbContext database,
        PasskeyCeremonies ceremonies,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (await ceremonies.CompleteSignInAsync(answer, httpContext, cancellationToken) is not { } assertion)
        {
            return PasskeyProblems.NotAccepted();
        }

        var now = timeProvider.GetUtcNow();

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        var account = await database.LockAccountAsync(assertion.AccountId, cancellationToken);

        if (account is not { Status: AccountStatus.Active } || !await RecordUseAsync(database, assertion, now, cancellationToken))
        {
            return PasskeyProblems.NotAccepted();
        }

        var session = SessionStarter.Add(database, account, SignInMethod.Passkey, now);

        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await SessionStarter.SendCookieAsync(httpContext, session);

        return TypedResults.Ok(SessionView.From(session));
    }

    /// <summary>
    /// False when the passkey was removed since it was checked, or another sign-in has stored the same or a higher count
    /// meanwhile. A count of zero means the device does not keep one.
    /// </summary>
    private static async Task<bool> RecordUseAsync(
        HoldFireDbContext database,
        PasskeyAssertion assertion,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var updated = await database.Passkeys
            .Where(passkey => passkey.AccountId == assertion.AccountId &&
                passkey.CredentialId == assertion.CredentialId &&
                (passkey.SignCount < assertion.SignCount || assertion.SignCount == 0))
            .ExecuteUpdateAsync(
                update => update
                    .SetProperty(passkey => passkey.SignCount, assertion.SignCount)
                    .SetProperty(passkey => passkey.IsBackedUp, assertion.IsBackedUp)
                    .SetProperty(passkey => passkey.LastUsedAt, now),
                cancellationToken);

        return updated == 1;
    }
}
