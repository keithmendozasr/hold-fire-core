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

    [TestCase(Decision.Shoot, 4)]
    [TestCase(Decision.NoShoot, 0)]
    public void OnlyARightCallKeepsTheGradersScore(
        Decision decision,
        int expected)
    {
        var attempt = Submitted(decision);

        Finish(attempt, new GraderOutput(4, "Feedback.", PointsCovered: [], PointsMissed: ["the knife"]));

        Assert.That(attempt.GradingStatus, Is.EqualTo(GradingStatus.Graded));
        Assert.That(attempt.Score, Is.EqualTo(expected));
        Assert.That(attempt.Feedback, Is.EqualTo("Feedback."));
        Assert.That(attempt.PromptVersionId, Is.EqualTo(PromptVersionId));
        Assert.That(attempt.GraderModelId, Is.EqualTo("model-1"));
    }

    [Test]
    public void ANoDecisionIsNeverScored()
    {
        var attempt = new Attempt { State = AttemptState.NoDecisionSubmitted, NoDecisionReason = NoDecisionReason.Hesitation };

        GradingRules.Request(attempt, Now);
        Finish(attempt, new GraderOutput(Feedback: "Feedback."));

        Assert.That(attempt.GradingStatus, Is.EqualTo(GradingStatus.Graded));
        Assert.That(attempt.Score, Is.Null);
    }

    [TestCase(NoDecisionReason.SceneReading, GraderTask.Feedback)]
    [TestCase(NoDecisionReason.CueInterpretation, GraderTask.Feedback)]
    [TestCase(NoDecisionReason.Hesitation, GraderTask.Feedback)]
    [TestCase(NoDecisionReason.Other, GraderTask.Feedback)]
    [TestCase(NoDecisionReason.FearOfError, GraderTask.Questions)]
    [TestCase(NoDecisionReason.Pace, null)]
    [TestCase(NoDecisionReason.Distraction, null)]
    public void TheReasonDecidesWhatTheGraderIsAsked(
        NoDecisionReason reason,
        GraderTask? expected)
    {
        var attempt = new Attempt { State = AttemptState.NoDecisionSubmitted, NoDecisionReason = reason };

        GradingRules.Request(attempt, Now);

        Assert.That(GradingRules.TaskFor(attempt), Is.EqualTo(expected));
        Assert.That(
            attempt.GradingStatus,
            Is.EqualTo(expected is null ? GradingStatus.NotRequired : GradingStatus.Pending));
    }

    [Test]
    public void GradingCountsAsInterruptedFromNinetySeconds()
    {
        var attempt = Submitted();

        clock.Advance(TimeSpan.FromSeconds(90) - TimeSpan.FromMilliseconds(1));
        Assert.That(GradingRules.IsInterrupted(attempt, Now), Is.False);

        clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.That(GradingRules.IsInterrupted(attempt, Now), Is.True);
    }

    [TestCase(GradingTrigger.Submit, GradingStatus.Pending)]
    [TestCase(GradingTrigger.TraineeRetry, GradingStatus.Pending)]
    [TestCase(GradingTrigger.Scheduled, GradingStatus.NotGraded)]
    public void OnlyAnInterruptedScheduledRunEndsTheWait(
        GradingTrigger trigger,
        GradingStatus expected)
    {
        var attempt = Submitted();

        Begin(attempt, trigger);
        clock.Advance(GradingRules.InterruptedAfter);
        GradingRules.Evaluate(attempt, Now);

        Assert.That(attempt.GradingStatus, Is.EqualTo(expected));
    }

    [Test]
    public void AnEarlierRunIsNotCurrentOnceAnotherBegins()
    {
        var attempt = Submitted();
        var first = Begin(attempt, GradingTrigger.Submit);
        var second = Begin(attempt, GradingTrigger.Scheduled);

        Assert.That(GradingRules.IsCurrentRun(attempt, first.Id), Is.False);
        Assert.That(GradingRules.IsCurrentRun(attempt, second.Id), Is.True);
    }

    [Test]
    public void AFinishedRunIsNoLongerCurrent()
    {
        var attempt = Submitted();
        var run = Begin(attempt, GradingTrigger.Submit);

        Finish(attempt, null);

        Assert.That(attempt.GradingStatus, Is.EqualTo(GradingStatus.NotGraded));
        Assert.That(GradingRules.IsCurrentRun(attempt, run.Id), Is.False);
    }

    [Test]
    public void TheGradingTimeCountsFromSubmitThroughAnInterruption()
    {
        var attempt = Submitted();

        Begin(attempt, GradingTrigger.Submit);
        clock.Advance(TimeSpan.FromSeconds(100));
        Begin(attempt, GradingTrigger.Scheduled);
        clock.Advance(TimeSpan.FromSeconds(4));
        Finish(attempt, new GraderOutput(4, "Feedback."));

        Assert.That(attempt.GradingTimeMs, Is.EqualTo(104_000));
    }

    [Test]
    public void TheGradingTimeCountsFromTheTraineesRetry()
    {
        var attempt = Submitted();

        Begin(attempt, GradingTrigger.Submit);
        Finish(attempt, null);
        clock.Advance(TimeSpan.FromHours(20));
        Begin(attempt, GradingTrigger.TraineeRetry);
        clock.Advance(TimeSpan.FromSeconds(6));
        Finish(attempt, new GraderOutput(4, "Feedback."));

        Assert.That(attempt.GradingTimeMs, Is.EqualTo(6_000));
    }

    [TestCase(2, true)]
    [TestCase(3, false)]
    public void AFourthRetryInADayIsOverTheLimit(
        int earlier,
        bool allowed) =>
        Assert.That(GradingRules.UnderRetryLimit(Enumerable.Repeat(Now, earlier), Now), Is.EqualTo(allowed));

    [Test]
    public void TheLimitStartsOverAtMidnightEastern()
    {
        var lateMonday = new DateTimeOffset(2026, 12, 8, 4, 59, 0, TimeSpan.Zero);
        var retries = Enumerable.Repeat(lateMonday, 3).ToList();

        Assert.That(GradingRules.UnderRetryLimit(retries, lateMonday), Is.False);
        Assert.That(GradingRules.UnderRetryLimit(retries, lateMonday.AddMinutes(1)), Is.True);
    }
}
