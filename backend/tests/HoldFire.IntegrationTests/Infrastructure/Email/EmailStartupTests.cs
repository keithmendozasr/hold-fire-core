using HoldFire.Api.Infrastructure.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Options;

namespace HoldFire.IntegrationTests.Infrastructure.Email;

/// <summary>ADR 0006: the app does not start without a sender that is safe for its environment.</summary>
[TestFixture]
public class EmailStartupTests
{
    private static void Start(
        string environment,
        string setting,
        string value)
    {
        using var factory = new HoldFireApiFactory(environment);
        using var configured = factory.WithWebHostBuilder(builder => builder.UseSetting($"{EmailOptions.Section}:{setting}", value));
        using var client = configured.CreateClient(new WebApplicationFactoryClientOptions());
    }

    [TestCase("Development", "Provider", "")]
    [TestCase("Development", "Provider", "Graph")]
    [TestCase("Development", "FromAddress", "")]
    [TestCase("Production", "Smtp:Security", "None")]
    [TestCase("Production", "Smtp:Security", "StartTlsWhenAvailable")]
    [TestCase("Production", "Smtp:Password", "")]
    public void AnIncompleteOrUnprotectedSenderStopsTheStart(
        string environment,
        string setting,
        string value) =>
        Assert.That(() => Start(environment, setting, value), Throws.TypeOf<OptionsValidationException>());

    [Test]
    public void TheLocalStackMaySendWithoutTls() =>
        Assert.That(() => Start("Development", "Smtp:Security", "None"), Throws.Nothing);
}
