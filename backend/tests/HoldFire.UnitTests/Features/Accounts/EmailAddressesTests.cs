using HoldFire.Api.Features.Accounts;

namespace HoldFire.UnitTests.Features.Accounts;

/// <summary>PRD 0002 15.7, and the one form in which an address is stored and looked up.</summary>
[TestFixture]
public class EmailAddressesTests
{
    [TestCase(" First.Last+Beta@Example.COM ", "first.last+beta@example.com")]
    [TestCase("a@b.co", "a@b.co")]
    public void AnAddressIsTrimmedAndLowerCased(
        string address,
        string normalized) =>
        Assert.That(EmailAddresses.Normalize(address), Is.EqualTo(normalized));

    [TestCase(null)]
    [TestCase("")]
    [TestCase("name")]
    [TestCase("name@host")]
    [TestCase("two@at@example.com")]
    [TestCase("name@example.com\r\nBcc: other@example.com")]
    [TestCase("\"quoted name\"@example.com")]
    [TestCase("n\u0430me@example.com", Description = "A Cyrillic letter that looks like an a.")]
    public void AnythingElseIsRefused(string? address) => Assert.That(EmailAddresses.Normalize(address), Is.Null);

    [TestCase("sam@holdfire.app", true)]
    [TestCase("sam@example.com", false)]
    [TestCase("sam@notholdfire.app", false)]
    [TestCase("sam@mail.holdfire.app", false)]
    [TestCase("sam@holdfire.app.example.com", false)]
    [TestCase(null, false)]
    public void OnlyAHoldFireMailboxCanBeAnAdmins(
        string? normalized,
        bool allowed) =>
        Assert.That(EmailAddresses.IsAdminAddress(normalized), Is.EqualTo(allowed));
}
