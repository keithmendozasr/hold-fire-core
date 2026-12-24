using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Features.Grading;
using Microsoft.Extensions.Time.Testing;

namespace HoldFire.UnitTests.Features.Grading;

/// <summary>PRD 0005 T1, T2, T7 and T9: the grading rules, on a fake clock.</summary>
[TestFixture]
public class GradingRulesTests
{
    private static readonly Guid PromptVersionId = Guid.CreateVersion7();

    private FakeTimeProvider clock = null!;

    private DateTimeOffset Now => clock.GetUtcNow();

    [SetUp]
    public void CreateClock() => clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 7, 15, 0, 0, TimeSpan.Zero));

    private Attempt Submitted(Decision decision = Decision.Shoot)
    {
        var attempt = new Attempt { State = AttemptState.Submitted, Decision = decision };

        GradingRules.Request(attempt, Now);

        return attempt;
    }

    private GradingRun Begin(
        Attempt attempt,
        GradingTrigger trigger)
    {
        var run = new GradingRun { Id = Guid.CreateVersion7(), Trigger = trigger, StartedAt = Now };

        GradingRules.Begin(attempt, run);

        return run;
    }

    private void Finish(
        Attempt attempt,
        GraderOutput? output) =>
        GradingRules.Finish(attempt, output, Decision.Shoot, PromptVersionId, "model-1", Now);
}
