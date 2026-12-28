namespace HoldFire.Api.Features.Sessions;

public enum SignInMethod
{
    /// <summary>A link sent to the account's email address: an invitation or a sign-in link.</summary>
    Link,

    Passkey,
}
