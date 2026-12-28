using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace HoldFire.IntegrationTests.Features.DevSignIn;

[TestFixture]
public class DevSignInEndpointsTests
{
    [Test]
    public void TheDevSignInIsNotMappedOutsideDevelopment()
    {
        using var factory = new HoldFireApiFactory("Production");

        var routes = factory.Services
            .GetRequiredService<EndpointDataSource>()
            .Endpoints
            .OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText);

        Assert.That(routes, Has.None.StartsWith("/dev"));
    }
}
