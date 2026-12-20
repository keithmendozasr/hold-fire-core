using System.Diagnostics.Metrics;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace HoldFire.Api.Infrastructure.DataProtection;

/// <summary>
/// Reports the Data Protection key ring as degraded, never unhealthy, when rotation looks broken (ADR 0002):
/// no unrevoked key is active now (the app has fallen back to an expired key, or has none), or none will still be
/// active once <see cref="WarningWindow"/> has passed. A restart would load the same ring, so this only alerts.
/// </summary>
public sealed class KeyRingHealthCheck : IHealthCheck
{
    public const string MeterName = "HoldFire.DataProtection";

    public static readonly TimeSpan WarningWindow = TimeSpan.FromDays(7);

    private readonly IKeyManager keyManager;

    private readonly TimeProvider timeProvider;

    private readonly ILogger<KeyRingHealthCheck> logger;

    private readonly Counter<long> degradedCounter;

    public KeyRingHealthCheck(
        IKeyManager keyManager,
        TimeProvider timeProvider,
        ILogger<KeyRingHealthCheck> logger,
        IMeterFactory meterFactory)
    {
        this.keyManager = keyManager;
        this.timeProvider = timeProvider;
        this.logger = logger;
        degradedCounter = meterFactory
            .Create(MeterName)
            .CreateCounter<long>("holdfire.data_protection.key_ring_degraded");
    }

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var usableKeys = keyManager
            .GetAllKeys()
            .Where(key => !key.IsRevoked)
            .ToList();

        if (!usableKeys.Any(key => IsActiveAt(key, now)))
        {
            return Task.FromResult(Degraded("No Data Protection key is active; the app has fallen back to an expired key or has none."));
        }

        if (!usableKeys.Any(key => IsActiveAt(key, now + WarningWindow)))
        {
            return Task.FromResult(Degraded($"The active Data Protection key expires within {WarningWindow.TotalDays} days and no later key is in the ring."));
        }

        return Task.FromResult(HealthCheckResult.Healthy());
    }

    private static bool IsActiveAt(IKey key, DateTimeOffset moment) => key.ActivationDate <= moment && moment < key.ExpirationDate;

    private HealthCheckResult Degraded(string description)
    {
        logger.LogWarning("Data Protection key ring degraded: {Description}", description);
        degradedCounter.Add(1);

        return HealthCheckResult.Degraded(description);
    }
}
