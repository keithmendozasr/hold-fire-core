using HoldFire.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace HoldFire.IntegrationTests.Infrastructure;

/// <summary>Hosts the API in-process against the test run's PostgreSQL, in the given environment.</summary>
public sealed class HoldFireApiFactory(string environment = "Development") : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting($"ConnectionStrings:{DataExtensions.ConnectionStringName}", PostgresDatabase.ConnectionString);
    }
}
