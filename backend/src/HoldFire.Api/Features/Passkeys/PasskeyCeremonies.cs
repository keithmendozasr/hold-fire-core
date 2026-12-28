using System.Text.Json;
using HoldFire.Api.Data;
using HoldFire.Api.Infrastructure.Passkeys;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.Passkeys;

/// <summary>What the browser passes to <c>navigator.credentials</c>, and the ID to answer with.</summary>
public sealed record PasskeyPrompt(
    Guid ChallengeId,
    JsonElement Options);

public sealed record PasskeyAnswer(
    Guid? ChallengeId,
    JsonElement? Credential);

/// <summary>
/// Keeps the challenge between the two requests of a registration or a sign-in. Answering uses it up even when the
/// answer is refused, so call the complete methods outside a transaction that could be rolled back.
/// </summary>
public sealed class PasskeyCeremonies(
    HoldFireDbContext database,
    IPasskeyVerifier verifier,
    TimeProvider timeProvider)
{
    public async Task<PasskeyPrompt> BeginRegistrationAsync(
        Account account,
        HttpContext httpContext,
        CancellationToken cancellationToken) =>
        await StoreAsync(await verifier.BeginRegistrationAsync(account, httpContext), account.Id, cancellationToken);

    public async Task<PasskeyPrompt> BeginSignInAsync(
        HttpContext httpContext,
        CancellationToken cancellationToken) =>
        await StoreAsync(await verifier.BeginSignInAsync(httpContext), null, cancellationToken);

    public async Task<Passkey?> CompleteRegistrationAsync(
        PasskeyAnswer answer,
        Guid accountId,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (await TakeStateAsync(answer, accountId, cancellationToken) is not { } state)
        {
            return null;
        }

        return await verifier.CheckRegistrationAsync(answer.Credential!.Value.GetRawText(), state, httpContext);
    }

    public async Task<PasskeyAssertion?> CompleteSignInAsync(
        PasskeyAnswer answer,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (await TakeStateAsync(answer, null, cancellationToken) is not { } state)
        {
            return null;
        }

        return await verifier.CheckSignInAsync(answer.Credential!.Value.GetRawText(), state, httpContext);
    }

    private async Task<PasskeyPrompt> StoreAsync(
        PasskeyCeremony ceremony,
        Guid? accountId,
        CancellationToken cancellationToken)
    {
        var challenge = new PasskeyChallenge
        {
            Id = Guid.NewGuid(),
            AccountId = accountId,
            State = ceremony.State,
            ExpiresAt = timeProvider.GetUtcNow() + PasskeyExtensions.ChallengeLifetime,
        };

        database.PasskeyChallenges.Add(challenge);
        await database.SaveChangesAsync(cancellationToken);

        return new PasskeyPrompt(challenge.Id, JsonElement.Parse(ceremony.OptionsJson));
    }

    /// <summary>The delete decides between two answers to one challenge: only one of them finds the row.</summary>
    private async Task<string?> TakeStateAsync(
        PasskeyAnswer answer,
        Guid? accountId,
        CancellationToken cancellationToken)
    {
        if (answer is not { ChallengeId: { } challengeId, Credential: not null })
        {
            return null;
        }

        var now = timeProvider.GetUtcNow();
        var challenge = database.PasskeyChallenges.Where(c => c.Id == challengeId && c.AccountId == accountId && c.ExpiresAt > now);
        var state = await challenge
            .Select(c => c.State)
            .SingleOrDefaultAsync(cancellationToken);

        return await challenge.ExecuteDeleteAsync(cancellationToken) == 1 ? state : null;
    }
}
