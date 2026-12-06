using System.Net;
using System.Net.Http.Json;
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

    [TestCase("/dev/sign-in")]
    [TestCase("/dev/sign-out")]
    public async Task DevRoutesAreNotMappedOutsideDevelopment(string path)
    {
        using var response = await client.PostAsync(path, JsonContent.Create(new { }));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }
}
