using HoldFire.Api.Infrastructure.PublicSite;

namespace HoldFire.UnitTests.Infrastructure.PublicSite;

/// <summary>The address goes into every emailed link and decides which site may use a passkey, so a wrong one must stop the API from starting.</summary>
[TestFixture]
public class PublicSiteOptionsTests
{
    [TestCase("https://app.holdfire.app", ExpectedResult = true)]
    [TestCase("https://app.holdfire.app/", ExpectedResult = true)]
    [TestCase("http://localhost:8081", ExpectedResult = true)]
    [TestCase("", ExpectedResult = false)]
    [TestCase("app.holdfire.app", ExpectedResult = false)]
    [TestCase("ftp://app.holdfire.app", ExpectedResult = false)]
    [TestCase("https://app.holdfire.app/training", ExpectedResult = false)]
    [TestCase("https://user@app.holdfire.app", ExpectedResult = false)]
    public bool TheAddressMustBeAnOriginAlone(string address) => new PublicSiteOptions { Address = address }.Origin is not null;

    [TestCase("app.holdfire.app", ExpectedResult = true)]
    [TestCase("holdfire.app", ExpectedResult = true)]
    [TestCase("", ExpectedResult = false)]
    [TestCase("fire.app", ExpectedResult = false)]
    [TestCase("other.holdfire.app", ExpectedResult = false)]
    public bool ThePasskeyDomainMustCoverTheAddress(string domain) =>
        new PublicSiteOptions { Address = "https://app.holdfire.app", PasskeyDomain = domain }.PasskeyDomainFits;
}
