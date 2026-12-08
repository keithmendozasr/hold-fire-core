using HoldFire.Api.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HoldFire.Sweep;

/// <summary>
/// Runs <see cref="AttemptSweep"/> once and exits. The host runs it on a schedule; locally,
/// <c>docker compose run --rm sweep</c>. Logs only counts, never attempt content.
/// </summary>
internal static class SweepProgram
{
    private static async Task<int> Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);

        builder.Logging
            .ClearProviders()
            .AddJsonConsole();
        builder.Services.AddDbContext<HoldFireDbContext>(options =>
            options.UseHoldFireDatabase(builder.Configuration.GetConnectionString(DataExtensions.ConnectionStringName)));

        using var host = builder.Build();
        await using var scope = host.Services.CreateAsyncScope();

        var database = scope.ServiceProvider.GetRequiredService<HoldFireDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<SweepResult>>();
        var result = await AttemptSweep.RunAsync(database, TimeProvider.System.GetUtcNow(), CancellationToken.None);

        logger.LogInformation(
            "Attempt sweep finished: {Updated} updated, {Skipped} skipped because a request changed them first.",
            result.Updated,
            result.Skipped);

        return 0;
    }
}
