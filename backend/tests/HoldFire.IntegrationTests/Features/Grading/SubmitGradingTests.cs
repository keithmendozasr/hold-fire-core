using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Features.Grading;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.IntegrationTests.Features.Grading;

/// <summary>
/// PRD 0005 T1, T2, T3, T5, T7 and T9: what submitting an attempt sends to the grader and stores. The rules are checked
/// in the unit tests. The scenario's correct decision is No Shoot, and this fixture's dates are in 2027.
/// </summary>
[TestFixture]
public class SubmitGradingTests
{
    private HoldFireApiFactory factory = null!;

    private ScenarioRun run = null!;

    [OneTimeSetUp]
    public async Task StartApi()
    {
        factory = new HoldFireApiFactory();
        factory.Clock.SetUtcNow(new DateTimeOffset(2027, 3, 10, 16, 0, 0, TimeSpan.Zero));
        run = new ScenarioRun(factory, await TestScenarios.CreateAsync(new DateOnly(2027, 3, 1)));
    }

    [OneTimeTearDown]
    public void StopApi() => factory.Dispose();

    [SetUp]
    public void ResetGrader() => factory.Grader.Reset();

    private static async Task<List<GraderCall>> CallsAsync(Guid attemptId)
    {
        await using var database = PostgresDatabase.CreateContext();

        return await database.GradingRuns
            .Where(gradingRun => gradingRun.AttemptId == attemptId)
            .SelectMany(gradingRun => gradingRun.Calls)
            .OrderBy(call => call.StartedAt)
            .ToListAsync();
    }
}
