using HoldFire.Api.Features.Accounts;
using HoldFire.Api.Infrastructure.Email;
using Microsoft.Extensions.Options;

namespace HoldFire.UnitTests.Features.Accounts;

/// <summary>ADR 0006: what an email says and what it never holds.</summary>
[TestFixture]
public class AccountEmailsTests
{
    private const string To = "trainee@example.com";

    private const string Support = "support@example.com";

    private static readonly Uri Link = new("https://app.example.com/sign-in#a-token");

    private static readonly AccountEmails Emails = new(Options.Create(new EmailOptions { SupportAddress = Support }));

    private static readonly EmailMessage[] WithLink =
    [
        Emails.Invitation(To, Link, TimeSpan.FromHours(48)),
        Emails.SignInLink(To, Link, TimeSpan.FromMinutes(10)),
        Emails.PasskeySetupLink(To, Link, TimeSpan.FromMinutes(30)),
    ];

    private static readonly EmailMessage[] All =
    [
        .. WithLink,
        Emails.UseYourPasskey(To),
        Emails.DeletionRequested(To),
        Emails.AccountDeleted(To),
    ];
}
