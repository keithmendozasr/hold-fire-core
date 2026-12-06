using HoldFire.Api.Features.Health;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Data;

public static class DataExtensions
{
    public const string ConnectionStringName = "HoldFire";

    /// <summary>
    /// Registers the database (ADR 0001). Sensitive-data logging is never enabled, so parameter values (reasoning
    /// and Other text) cannot reach logs through EF Core. Migrations run as a separate step, never at startup.
    /// </summary>
    public static WebApplicationBuilder AddHoldFireData(this WebApplicationBuilder builder)
    {
        var connectionString = builder.Configuration.GetConnectionString(ConnectionStringName);

        builder.Services.AddDbContext<HoldFireDbContext>(options => options
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention());

        builder.Services
            .AddHealthChecks()
            .AddDbContextCheck<HoldFireDbContext>("database", tags: [HealthEndpoints.ReadyTag]);

        return builder;
    }
}
