using HoldFire.Api.Data;
using HoldFire.Api.Features.Grading;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HoldFire.Sweep;

/// <summary>Logs only counts, never attempt content.</summary>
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
        builder.Services.AddSingleton(TimeProvider.System);
        builder.AddHoldFireGrading();

        builder.Services.Configure<ConsoleLifetimeOptions>(options => options.SuppressStatusMessages = true);

        using var host = builder.Build();

        // Starting the host is what makes SIGTERM (a scheduler timeout or container stop) raise ApplicationStopping.
        await host.StartAsync();

        await using var scope = host.Services.CreateAsyncScope();

        var database = scope.ServiceProvider.GetRequiredService<HoldFireDbContext>();
        var grading = scope.ServiceProvider.GetRequiredService<GradingService>();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<SweepResult>>();
        var stopping = host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
        SweepResult result;
        GradingSweepResult gradingResult;
        SignInSweepResult signInResult;

        try
        {
            result = await AttemptSweep.RunAsync(
                database,
                TimeProvider.System.GetUtcNow(),
                logger,
                stopping);
            gradingResult = await GradingSweep.RunAsync(
                database,
                grading,
                TimeProvider.System,
                logger,
                stopping);
            signInResult = await SignInSweep.RunAsync(database, TimeProvider.System.GetUtcNow(), logger, stopping);
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("The sweep stopped before it finished; the next run picks up the rest.");

            return 1;
        }

        await host.StopAsync();

        logger.LogInformation(
            "Attempt sweep finished: {Updated} updated, {Skipped} skipped because a request changed them first, {Failed} failed.",
            result.Updated,
            result.Skipped,
            result.Failed);
        logger.LogInformation(
            "Grading sweep finished: {Tried} tried again, {GivenUp} given up on, {Skipped} skipped because something else changed them first, {Failed} failed.",
            gradingResult.Tried,
            gradingResult.GivenUp,
            gradingResult.Skipped,
            gradingResult.Failed);
        logger.LogInformation(
            "Sign-in sweep finished: {Sessions} sessions, {Links} links and {Challenges} passkey challenges deleted, {Failed} expired sessions could not be ended.",
            signInResult.Sessions,
            signInResult.Links,
            signInResult.Challenges,
            signInResult.Failed);

        return result.Failed + gradingResult.Failed + signInResult.Failed == 0 ? 0 : 1;
    }
}
