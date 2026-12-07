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

    [Test]
    public async Task ActiveKeyBeyondTheWarningWindowIsHealthy()
    {
        keyManager.Add(Now.AddDays(-30), Now.AddDays(60));

        Assert.That(await CheckAsync(), Is.EqualTo(HealthStatus.Healthy));
    }

    [Test]
    public async Task ActiveKeyNearExpiryWithASuccessorIsHealthy()
    {
        keyManager.Add(Now.AddDays(-85), Now.AddDays(5));
        keyManager.Add(Now.AddDays(2), Now.AddDays(92));

        Assert.That(await CheckAsync(), Is.EqualTo(HealthStatus.Healthy));
    }

    [Test]
    public async Task ActiveKeyExpiringAtTheEndOfTheWarningWindowIsDegraded()
    {
        keyManager.Add(Now.AddDays(-83), Now + KeyRingHealthCheck.WarningWindow);

        Assert.That(await CheckAsync(), Is.EqualTo(HealthStatus.Degraded));
    }

    [Test]
    public async Task ActiveKeyExpiringJustAfterTheWarningWindowIsHealthy()
    {
        keyManager.Add(Now.AddDays(-83), Now + KeyRingHealthCheck.WarningWindow + TimeSpan.FromTicks(1));

        Assert.That(await CheckAsync(), Is.EqualTo(HealthStatus.Healthy));
    }

    [Test]
    public async Task KeyRingIsDegradedOnceTheOnlyKeyHasExpired()
    {
        keyManager.Add(Now.AddDays(-30), Now.AddDays(60));

        clock.Advance(TimeSpan.FromDays(60));

        Assert.That(await CheckAsync(), Is.EqualTo(HealthStatus.Degraded));
    }

    [Test]
    public async Task EmptyKeyRingIsDegraded() => Assert.That(await CheckAsync(), Is.EqualTo(HealthStatus.Degraded));

    [Test]
    public async Task RevokedKeyDoesNotCountAsActive()
    {
        keyManager.Add(Now.AddDays(-30), Now.AddDays(60), revoked: true);

        Assert.That(await CheckAsync(), Is.EqualTo(HealthStatus.Degraded));
    }
}
