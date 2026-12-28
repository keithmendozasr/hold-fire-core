using HoldFire.Api.Data;

namespace HoldFire.Api.Infrastructure.Passkeys;

/// <summary>The options go to the browser. The state stays on the server and is needed to check the browser's answer.</summary>
public sealed record PasskeyCeremony(
    string OptionsJson,
    string State);

/// <summary>What a passkey said about itself when it signed in.</summary>
public sealed record PasskeyAssertion(
    Guid AccountId,
    byte[] CredentialId,
    long SignCount,
    bool IsBackedUp);

/// <summary>
/// The boundary around the WebAuthn checks (ADR 0005). It decides whether an answer is genuine and nothing else:
/// whether the account may sign in, and storing the result, are the caller's.
/// </summary>
public interface IPasskeyVerifier
{
    Task<PasskeyCeremony> BeginRegistrationAsync(
        Account account,
        HttpContext httpContext);

    Task<PasskeyCeremony> BeginSignInAsync(HttpContext httpContext);

    /// <summary>The new passkey, without an ID, account or time; null when the answer is not accepted.</summary>
    Task<Passkey?> CheckRegistrationAsync(
        string credentialJson,
        string state,
        HttpContext httpContext);

    /// <summary>Null when the answer is not accepted.</summary>
    Task<PasskeyAssertion?> CheckSignInAsync(
        string credentialJson,
        string state,
        HttpContext httpContext);
}
