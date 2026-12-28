namespace HoldFire.Api.Infrastructure.Email;

/// <summary>The kinds of email the app sends (ADR 0006). The kind is what a failed send is logged by.</summary>
public enum EmailKind
{
    Invitation,
    SignInLink,
    PasskeySetupLink,
    UseYourPasskey,
    DeletionRequested,
    AccountDeleted,
}

/// <summary>The body can hold a live link, so a message must never be logged.</summary>
public sealed record EmailMessage(
    EmailKind Kind,
    string To,
    string Subject,
    string Text,
    string Html);
