using System.Net;
using HoldFire.Api.Features.Health;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace HoldFire.IntegrationTests.Features.Health;

[TestFixture]
public class HealthEndpointsTests
{
    private WebApplicationFactory<Program> factory = null!;

    private HttpClient client = null!;

    [OneTimeSetUp]
    public void StartApiWithFailingReadinessCheck()
    {
        factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(host => host.ConfigureTestServices(services => services
                .AddHealthChecks()
                .AddCheck("failing-dependency", () => HealthCheckResult.Unhealthy(), [HealthEndpoints.ReadyTag])));

        client = factory.CreateClient();
    }

    [OneTimeTearDown]
    public void StopApi()
    {
        client.Dispose();
        factory.Dispose();
    }

    [TestCase(HealthEndpoints.LivePath, HttpStatusCode.OK, "Healthy")]
    [TestCase(HealthEndpoints.ReadyPath, HttpStatusCode.ServiceUnavailable, "Unhealthy")]
    public async Task OnlyReadinessRunsReadyTaggedChecks(string path, HttpStatusCode expectedStatus, string expectedBody)
    {
        using var response = await client.GetAsync(path);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode, Is.EqualTo(expectedStatus));
            Assert.That(body, Is.EqualTo(expectedBody));
        });
    }
}
