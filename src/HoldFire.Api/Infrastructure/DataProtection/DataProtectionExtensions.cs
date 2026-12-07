using HoldFire.Api.Features.Health;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace HoldFire.Api.Infrastructure.DataProtection;

public static class DataProtectionExtensions
{
    /// <summary>Shared by every instance, so all instances read each other's cookies (ADR 0002).</summary>
    public const string ApplicationName = "holdfire";

    public static WebApplicationBuilder AddHoldFireDataProtection(this WebApplicationBuilder builder)
    {
        var repository = new EnvironmentXmlRepository(builder.Configuration[EnvironmentXmlRepository.ConfigurationKey]);

        builder.Services
            .AddDataProtection()
            .SetApplicationName(ApplicationName)
            .DisableAutomaticKeyGeneration();

        builder.Services.Configure<KeyManagementOptions>(options => options.XmlRepository = repository);
        builder.Services
            .AddHealthChecks()
            .AddCheck<KeyRingHealthCheck>(
                "data-protection-key-ring",
                failureStatus: HealthStatus.Degraded,
                tags: [HealthEndpoints.ReadyTag]);

        return builder;
    }
}
