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
}
