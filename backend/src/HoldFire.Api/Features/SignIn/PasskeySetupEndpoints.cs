using System.Text.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Features.Accounts;
using HoldFire.Api.Features.Passkeys;
using HoldFire.Api.Infrastructure.ClientAddress;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.SignIn;

public sealed record PasskeySetupOptionsRequest(string? Token);

/// <summary>The name is needed only with an admin's invitation.</summary>
public sealed record PasskeySetupRequest(
    string? Token,
    string? Name,
    Guid? ChallengeId,
    JsonElement? Credential);

/// <summary>
/// Registers a passkey on an admin account from its invitation or a setup link, and does nothing else: it starts no
/// session, so the admin signs in with the new passkey next (ADR 0005). A refused passkey leaves the link usable.
/// </summary>
public static class PasskeySetupEndpoints
{
    private static readonly LinkPurpose[] Purposes = [LinkPurpose.Invitation, LinkPurpose.PasskeySetup];

    public static IEndpointRouteBuilder MapPasskeySetupEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints
            .MapGroup("/passkey-setup")
            .AllowAnonymous()
            .RequireRateLimiting(ClientAddressExtensions.SignInLimit);

        group.MapPost("/options", BeginAsync);
        group.MapPost("", RegisterAsync);

        return endpoints;
    }

    private static async Task<Results<Ok<PasskeyPrompt>, ProblemHttpResult>> BeginAsync(
        PasskeySetupOptionsRequest request,
        HoldFireDbContext database,
        PasskeyCeremonies ceremonies,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (await AccountLinks.FindUsableAsync(database, request.Token, Purposes, timeProvider.GetUtcNow(), cancellationToken) is not { } link)
        {
            return SignInProblems.LinkNotValid();
        }

        var account = await database.Accounts
            .AsNoTracking()
            .SingleAsync(a => a.Id == link.AccountId, cancellationToken);

        return IsActiveAdmin(account)
            ? TypedResults.Ok(await ceremonies.BeginRegistrationAsync(account, httpContext, cancellationToken))
            : SignInProblems.LinkNotValid();
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> RegisterAsync(
        PasskeySetupRequest request,
        HoldFireDbContext database,
        PasskeyCeremonies ceremonies,
        TimeProvider timeProvider,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        if (await AccountLinks.FindUsableAsync(database, request.Token, Purposes, now, cancellationToken) is not { } link)
        {
            return SignInProblems.LinkNotValid();
        }

        var name = AccountNames.Normalize(request.Name);

        if (link.Purpose == LinkPurpose.Invitation && name is null)
        {
            return SignInProblems.NameNotValid();
        }

        var answer = new PasskeyAnswer(request.ChallengeId, request.Credential);

        if (await ceremonies.CompleteRegistrationAsync(answer, link.AccountId, httpContext, cancellationToken) is not { } passkey)
        {
            return PasskeyProblems.NotAccepted();
        }

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        var account = await database.LockAccountAsync(link.AccountId, cancellationToken);

        if (account is null || !IsActiveAdmin(account) || !await AccountLinks.TryUseAsync(database, link.Id, now, cancellationToken))
        {
            return SignInProblems.LinkNotValid();
        }

        if (link.Purpose == LinkPurpose.Invitation)
        {
            account.Name = name;
        }

        account.SetUpAt ??= now;
        MyPasskeyEndpoints.Add(database, account, passkey, now);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return TypedResults.NoContent();
    }

    private static bool IsActiveAdmin(Account account) => account is { Status: AccountStatus.Active, Role: not AccountRole.Trainee };
}
