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

    [Test]
    public async Task AnInterruptedAttemptIsGraded()
    {
        var attemptId = await InterruptedAsync();

        factory.Clock.Advance(GradingRules.InterruptedAfter);

        var result = await SweepAsync();
        var stored = await ScenarioRun.StoredAsync(attemptId);

        Assert.That(result, Is.EqualTo(new GradingSweepResult(1, 0, 0, 0)));
        Assert.That(stored.GradingStatus, Is.EqualTo(GradingStatus.Graded));
        Assert.That(stored.Score, Is.EqualTo(FakeGraderClient.Score));
    }

    [Test]
    public async Task GradingThatMayStillBeRunningIsLeftAlone()
    {
        var attemptId = await InterruptedAsync();

        factory.Clock.Advance(GradingRules.InterruptedAfter - TimeSpan.FromSeconds(1));
        await SweepAsync();

        Assert.That((await ScenarioRun.StoredAsync(attemptId)).GradingStatus, Is.EqualTo(GradingStatus.Pending));
        Assert.That(factory.Grader.Requests, Is.Empty);
    }

    [Test]
    public async Task AFailedScheduledTryEndsAsNotGraded()
    {
        var attemptId = await InterruptedAsync();

        factory.Grader.EnqueueFailedRun();
        factory.Clock.Advance(GradingRules.InterruptedAfter);
        await SweepAsync();

        Assert.That((await ScenarioRun.StoredAsync(attemptId)).GradingStatus, Is.EqualTo(GradingStatus.NotGraded));
    }

    [Test]
    public async Task AnInterruptedScheduledTryIsNotTriedAgain()
    {
        var attemptId = await InterruptedAsync(GradingTrigger.Scheduled);

        factory.Clock.Advance(GradingRules.InterruptedAfter);

        var result = await SweepAsync();

        Assert.That(result, Is.EqualTo(new GradingSweepResult(0, 1, 0, 0)));
        Assert.That((await ScenarioRun.StoredAsync(attemptId)).GradingStatus, Is.EqualTo(GradingStatus.NotGraded));
        Assert.That(factory.Grader.Requests, Is.Empty);
    }
}
