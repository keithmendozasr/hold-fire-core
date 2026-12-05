using System.Net;
using HoldFire.Api.Features.Health;
using Microsoft.AspNetCore.Mvc.Testing;

namespace HoldFire.IntegrationTests.Features.Health;

[TestFixture]
public class HealthEndpointsTests
{
    private WebApplicationFactory<Program> factory = null!;

    private HttpClient client = null!;

    [OneTimeSetUp]
    public void StartApi()
    {
        factory = new WebApplicationFactory<Program>();
        client = factory.CreateClient();
    }

    [OneTimeTearDown]
    public void StopApi()
    {
        client.Dispose();
        factory.Dispose();
    }

    [TestCase(HealthEndpoints.LivePath)]
    [TestCase(HealthEndpoints.ReadyPath)]
    public async Task HealthEndpointReportsHealthy(string path)
    {
        using var response = await client.GetAsync(path);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(body, Is.EqualTo("Healthy"));
        });
    }
}
