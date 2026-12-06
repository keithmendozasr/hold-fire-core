using HoldFire.Api.Infrastructure.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace HoldFire.UnitTests.Infrastructure.DataProtection;

[TestFixture]
public class KeyRingHealthCheckTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    private FakeTimeProvider clock = null!;

    private FakeKeyManager keyManager = null!;

    private KeyRingHealthCheck healthCheck = null!;

    [SetUp]
    public void CreateHealthCheck()
    {
        clock = new FakeTimeProvider(Now);
        keyManager = new FakeKeyManager();
        healthCheck = new KeyRingHealthCheck(
            keyManager,
            clock,
            NullLogger<KeyRingHealthCheck>.Instance,
            new FakeMeterFactory());
    }

    private async Task<HealthStatus> CheckAsync() => (await healthCheck.CheckHealthAsync(new HealthCheckContext())).Status;
}
