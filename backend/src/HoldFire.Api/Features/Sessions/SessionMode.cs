namespace HoldFire.Api.Features.Sessions;

/// <summary>What a session is for. An admin session is refused by the training APIs, and a trainee session by the admin APIs, whatever the account's role.</summary>
public enum SessionMode
{
    Trainee,
    Admin,
}
