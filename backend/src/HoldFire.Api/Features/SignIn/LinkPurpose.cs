namespace HoldFire.Api.Features.SignIn;

public enum LinkPurpose
{
    /// <summary>Sets up a new account. A trainee is signed in by it; an admin registers their first passkey with it.</summary>
    Invitation,

    /// <summary>Signs a trainee in. Never made for an admin.</summary>
    SignIn,

    /// <summary>Registers a passkey on an admin account and does nothing else.</summary>
    PasskeySetup,
}
