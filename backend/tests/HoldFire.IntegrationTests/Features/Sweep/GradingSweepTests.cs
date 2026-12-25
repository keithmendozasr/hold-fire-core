using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Features.Grading;
using HoldFire.IntegrationTests.Infrastructure;
using HoldFire.Sweep;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace HoldFire.IntegrationTests.Features.Sweep;

/// <summary>
/// PRD 0005 T2: the scheduled job grades interrupted attempts once more. The job covers the whole shared database, so
/// this fixture's dates are in 2034 and it first settles what other fixtures left waiting.
/// </summary>
[TestFixture]
[NonParallelizable]
public class GradingSweepTests
{
    private HoldFireApiFactory factory = null!;

    private ScenarioRun run = null!;

    [OneTimeSetUp]
    public async Task StartApi()
    {
        factory = new HoldFireApiFactory();
        factory.Clock.SetUtcNow(new DateTimeOffset(2034, 3, 10, 16, 0, 0, TimeSpan.Zero));
        run = new ScenarioRun(factory, await TestScenarios.CreateAsync(new DateOnly(2034, 3, 1)));
    }

    [OneTimeTearDown]
    public void StopApi() => factory.Dispose();

    [SetUp]
    public async Task Reset()
    {
        factory.Grader.Reset();

        await using var database = PostgresDatabase.CreateContext();

        await database.Attempts
            .Where(attempt => attempt.GradingStatus == GradingStatus.Pending)
            .ExecuteUpdateAsync(set => set.SetProperty(attempt => attempt.GradingStatus, GradingStatus.NotGraded));
    }

    /// <summary>As the database looks when the server was stopped after saving the submission and before the grade.</summary>
    private async Task<Guid> InterruptedAsync(GradingTrigger trigger = GradingTrigger.Submit)
    {
        using var trainee = await run.SignInAsync();
        var attemptId = await run.CallAsync(trainee, Decision.NoShoot);
        var now = factory.Clock.GetUtcNow();
        await using var database = PostgresDatabase.CreateContext();
        var attempt = await database.Attempts.SingleAsync(a => a.Id == attemptId);

        AttemptRules.SubmitReasoning(attempt, ScenarioRun.Reasoning, now);
        GradingService.Begin(database, attempt, trigger, now);
        await database.SaveChangesAsync();

        return attemptId;
    }

    private async Task<GradingSweepResult> SweepAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();

        return await GradingSweep.RunAsync(
            scope.ServiceProvider.GetRequiredService<HoldFireDbContext>(),
            scope.ServiceProvider.GetRequiredService<GradingService>(),
            factory.Clock,
            NullLogger.Instance,
            CancellationToken.None);
    }
}
