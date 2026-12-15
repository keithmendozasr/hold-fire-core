using HoldFire.Api.Data;
using HoldFire.Api.Infrastructure.Media;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace HoldFire.IntegrationTests.Infrastructure;

/// <summary>
/// Hosts the API in-process against the test run's PostgreSQL, in the given environment, on a fake clock the tests
/// move, with test images. Cookies are protected with ephemeral keys, since the deployed key ring is not present in tests.
/// <paramref name="configureServices"/> lets a test replace or add services, for example to make the database fail.
/// </summary>
public sealed class HoldFireApiFactory(
    string environment = "Development",
    Action<IServiceCollection>? configureServices = null) : WebApplicationFactory<Program>
{
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 7, 15, 0, 0, TimeSpan.Zero));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting($"ConnectionStrings:{DataExtensions.ConnectionStringName}", PostgresDatabase.ConnectionString);
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton<IMediaStore, FakeMediaStore>();
            services
                .AddDataProtection()
                .UseEphemeralDataProtectionProvider();
            configureServices?.Invoke(services);
        });
    }
}
