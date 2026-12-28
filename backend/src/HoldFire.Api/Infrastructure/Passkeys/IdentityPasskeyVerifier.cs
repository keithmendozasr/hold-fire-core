using HoldFire.Api.Data;
using Microsoft.AspNetCore.Identity;

namespace HoldFire.Api.Infrastructure.Passkeys;

/// <summary>Uses the passkey support in ASP.NET Core Identity, and no other part of it (ADR 0005).</summary>
public sealed class IdentityPasskeyVerifier(
    IPasskeyHandler<Account> handler,
    ILogger<IdentityPasskeyVerifier> logger) : IPasskeyVerifier
{
    public async Task<PasskeyCeremony> BeginRegistrationAsync(
        Account account,
        HttpContext httpContext)
    {
        var name = account.Email ?? throw new InvalidOperationException("Only an account with an email address can have a passkey.");
        var user = new PasskeyUserEntity
        {
            Id = account.Id.ToString(),
            Name = name,
            DisplayName = account.Name ?? name,
        };
        var result = await handler.MakeCreationOptionsAsync(user, httpContext);

        return new PasskeyCeremony(result.CreationOptionsJson, result.AttestationState!);
    }

    public async Task<PasskeyCeremony> BeginSignInAsync(HttpContext httpContext)
    {
        var result = await handler.MakeRequestOptionsAsync(user: null, httpContext);

        return new PasskeyCeremony(result.RequestOptionsJson, result.AssertionState!);
    }

    public async Task<Passkey?> CheckRegistrationAsync(
        string credentialJson,
        string state,
        HttpContext httpContext)
    {
        var result = await handler.PerformAttestationAsync(new PasskeyAttestationContext
        {
            HttpContext = httpContext,
            CredentialJson = credentialJson,
            AttestationState = state,
        });

        if (!result.Succeeded)
        {
            LogRefusal("registration", result.Failure);

            return null;
        }

        return new Passkey
        {
            CredentialId = result.Passkey.CredentialId,
            PublicKey = result.Passkey.PublicKey,
            SignCount = result.Passkey.SignCount,
            Transports = [.. result.Passkey.Transports ?? []],
            IsBackupEligible = result.Passkey.IsBackupEligible,
            IsBackedUp = result.Passkey.IsBackedUp,
        };
    }

    public async Task<PasskeyAssertion?> CheckSignInAsync(
        string credentialJson,
        string state,
        HttpContext httpContext)
    {
        var result = await handler.PerformAssertionAsync(new PasskeyAssertionContext
        {
            HttpContext = httpContext,
            CredentialJson = credentialJson,
            AssertionState = state,
        });

        if (!result.Succeeded)
        {
            LogRefusal("sign-in", result.Failure);

            return null;
        }

        return new PasskeyAssertion(
            result.User.Id,
            result.Passkey.CredentialId,
            result.Passkey.SignCount,
            result.Passkey.IsBackedUp);
    }

    /// <summary>Only the type of an unexpected error: its message can quote what the browser sent.</summary>
    private void LogRefusal(
        string ceremony,
        PasskeyException? failure) =>
        logger.LogWarning(
            "A passkey {Ceremony} was refused: {Reason}",
            ceremony,
            failure?.InnerException?.GetType().Name ?? failure?.Message);
}
