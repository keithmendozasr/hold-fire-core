using System.Net;
using HoldFire.Api.Infrastructure.Email;
using Microsoft.Extensions.Options;

namespace HoldFire.Api.Features.Accounts;

/// <summary>
/// The wording of every email (ADR 0006): plain, with no images and no tracking. A subject shows on a locked phone, so
/// it never holds a link, a name or anything about training.
/// </summary>
public sealed class AccountEmails(IOptions<EmailOptions> options)
{
    public EmailMessage Invitation(
        string to,
        Uri link,
        TimeSpan lifetime) =>
        Compose(
            EmailKind.Invitation,
            to,
            "Your Hold Fire invitation",
            ["You have been invited to Hold Fire. Open this link to set up your account:"],
            link,
            [$"The link works once and expires in {Describe(lifetime)}. If you did not expect this email, you can ignore it."]);

    public EmailMessage SignInLink(
        string to,
        Uri link,
        TimeSpan lifetime) =>
        Compose(
            EmailKind.SignInLink,
            to,
            "Your Hold Fire sign-in link",
            ["Open this link to sign in to Hold Fire:"],
            link,
            [
                $"The link works once and expires in {Describe(lifetime)}. It signs in the browser you open it in.",
                "If you did not ask for it, you can ignore this email. Do not share the link with anyone.",
            ]);

    public EmailMessage PasskeySetupLink(
        string to,
        Uri link,
        TimeSpan lifetime) =>
        Compose(
            EmailKind.PasskeySetupLink,
            to,
            "Set up your Hold Fire passkey",
            ["A super-admin sent you this link to set up a new passkey. Your earlier passkeys no longer work."],
            link,
            [
                $"The link works once and expires in {Describe(lifetime)}. After setting up the passkey, sign in with it.",
                "If you did not expect this email, tell a super-admin now.",
            ]);

    public EmailMessage UseYourPasskey(string to) =>
        Compose(
            EmailKind.UseYourPasskey,
            to,
            "Signing in to Hold Fire",
            [
                "Someone asked for a sign-in link for this address. This account signs in with a passkey, so no link was sent.",
                "To sign in, choose the passkey option on the sign-in screen. If you have lost your passkey, contact a super-admin.",
            ]);

    public EmailMessage DeletionRequested(string to) =>
        Compose(
            EmailKind.DeletionRequested,
            to,
            "We received your Hold Fire request",
            [
                "We received your request to delete your account. An admin will carry it out within 10 business days.",
                "Until then your account works as before, and you can withdraw the request in your account settings.",
            ]);

    public EmailMessage AccountDeleted(string to) =>
        Compose(
            EmailKind.AccountDeleted,
            to,
            "Your Hold Fire account",
            ["Your account has been deleted, as you asked. We no longer keep this email address, so this is the last email you will get from us."]);

    private EmailMessage Compose(
        EmailKind kind,
        string to,
        string subject,
        IReadOnlyList<string> before,
        Uri? link = null,
        IReadOnlyList<string>? after = null)
    {
        string[] closing = [.. after ?? [], $"For help, write to {options.Value.SupportAddress}. Replies to this email are not read."];
        string[] textParts = [.. before, .. link is null ? Array.Empty<string>() : [link.AbsoluteUri], .. closing];
        string[] htmlParts =
        [
            .. before.Select(Paragraph),
            .. link is null ? Array.Empty<string>() : [LinkParagraph(link)],
            .. closing.Select(Paragraph),
        ];

        return new EmailMessage(
            kind,
            to,
            subject,
            string.Join("\n\n", textParts) + "\n",
            $"<!doctype html><html lang=\"en\"><body>{string.Concat(htmlParts)}</body></html>");
    }

    private static string Paragraph(string text) => $"<p>{WebUtility.HtmlEncode(text)}</p>";

    private static string LinkParagraph(Uri link)
    {
        var address = WebUtility.HtmlEncode(link.AbsoluteUri);

        return $"<p><a href=\"{address}\">{address}</a></p>";
    }

    private static string Describe(TimeSpan lifetime) =>
        lifetime >= TimeSpan.FromHours(1) ? $"{lifetime.TotalHours:0} hours" : $"{lifetime.TotalMinutes:0} minutes";
}
