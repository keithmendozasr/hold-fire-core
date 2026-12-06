using HoldFire.IntegrationTests.Infrastructure;

namespace HoldFire.IntegrationTests.Features.DevSignIn;

[TestFixture]
public class DevSignInEndpointsTests
{
    private HoldFireApiFactory factory = null!;

    private HttpClient client = null!;

    [OneTimeSetUp]
    public void StartApiOutsideDevelopment()
    {
        factory = new HoldFireApiFactory("Production");
        client = factory.CreateClient();
    }

    [OneTimeTearDown]
    public void StopApi()
    {
        client.Dispose();
        factory.Dispose();
    }
}
