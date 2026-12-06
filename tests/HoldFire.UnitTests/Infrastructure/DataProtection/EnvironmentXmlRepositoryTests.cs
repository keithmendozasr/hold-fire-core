using System.Xml.Linq;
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

    [Test]
    public void MalformedRingFailsWithoutEchoingIt()
    {
        const string malformed = "<repository><key id=\"secret-material\">";

        var error = Assert.Throws<InvalidOperationException>(() => new EnvironmentXmlRepository(malformed));

        Assert.Multiple(() =>
        {
            Assert.That(error!.Message, Does.Contain(EnvironmentXmlRepository.ConfigurationKey));
            Assert.That(error.Message, Does.Not.Contain("secret-material"));
            Assert.That(error.InnerException, Is.Null);
        });
    }

    [Test]
    public void RefusesToStoreKeys()
    {
        var repository = new EnvironmentXmlRepository("<repository />");

        Assert.Throws<InvalidOperationException>(() => repository.StoreElement(new XElement("key"), "new-key"));
    }
}
