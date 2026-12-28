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

    [TestCaseSource(nameof(WithLink))]
    public void ALinkIsInBothBodiesAndNeverInTheSubject(EmailMessage message)
    {
        Assert.That(message.Text.Split('\n'), Does.Contain(Link.AbsoluteUri));
        Assert.That(message.Html, Does.Contain($"href=\"{Link.AbsoluteUri}\""));
        Assert.That(message.Subject, Does.Not.Contain("http"));
    }

    [TestCaseSource(nameof(All))]
    public void EveryMessageGivesTheSupportAddressAndLoadsNothingRemote(EmailMessage message)
    {
        Assert.That(message.Text, Does.Contain(Support));
        Assert.That(message.Html, Does.Contain(Support));
        Assert.That(message.Html, Does.Not.Contain("<img").And.Not.Contain("src=").And.Not.Contain("url("));
    }

    [Test]
    public void TheLifetimeIsGivenInHoursOrMinutes()
    {
        Assert.That(WithLink[0].Text, Does.Contain("expires in 48 hours"));
        Assert.That(WithLink[1].Text, Does.Contain("expires in 10 minutes"));
    }
}
