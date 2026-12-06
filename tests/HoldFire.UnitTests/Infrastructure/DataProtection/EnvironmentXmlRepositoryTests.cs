using HoldFire.Api.Infrastructure.DataProtection;

namespace HoldFire.UnitTests.Infrastructure.DataProtection;

[TestFixture]
public class EnvironmentXmlRepositoryTests
{
    [Test]
    public void LoadsEveryKeyInTheRing()
    {
        var repository = new EnvironmentXmlRepository("<repository><key id=\"a\" /><key id=\"b\" /></repository>");

        var ids = repository
            .GetAllElements()
            .Select(element => (string?)element.Attribute("id"));

        Assert.That(ids, Is.EqualTo(new[] { "a", "b" }));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void MissingOrEmptyRingLoadsNoKeys(string? keyRingXml)
    {
        var repository = new EnvironmentXmlRepository(keyRingXml);

        Assert.That(repository.GetAllElements(), Is.Empty);
    }
}
