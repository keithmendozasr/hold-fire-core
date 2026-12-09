using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using Microsoft.Extensions.Time.Testing;

namespace HoldFire.UnitTests.Features.Attempts;

[TestFixture]
public class AttemptRulesTests
{
    private const int DisplayTimeMs = 1500;

    private const string ValidReasoning = "He raised the object toward me.";

    private static readonly DateTimeOffset Start = new(2026, 12, 7, 15, 0, 0, TimeSpan.Zero);

    private FakeTimeProvider clock = null!;

    private DateTimeOffset Now => clock.GetUtcNow();

    [SetUp]
    public void CreateClock() => clock = new FakeTimeProvider(Start);

    private Attempt Reading() =>
        new()
        {
            State = AttemptState.Reading,
            DisplayTimeMs = DisplayTimeMs,
            StartedAt = Now,
            LastActivityAt = Now,
        };

    private Attempt ImageIssued()
    {
        var attempt = Reading();

        AttemptRules.Ready(attempt, Now);

        return attempt;
    }

    private Attempt ImageServed()
    {
        var attempt = ImageIssued();

        AttemptRules.ImageServed(attempt, Now);

        return attempt;
    }

    private Attempt ImageShown()
    {
        var attempt = ImageServed();

        AttemptRules.ImageRendered(attempt, Now);

        return attempt;
    }

    /// <summary>An attempt whose image has just hidden; the call clock starts now.</summary>
    private Attempt ImageHidden()
    {
        var attempt = ImageShown();

        clock.Advance(TimeSpan.FromMilliseconds(DisplayTimeMs));

        return attempt;
    }

    private Attempt Reasoning()
    {
        var attempt = ImageHidden();

        AttemptRules.Call(attempt, Decision.Shoot, Now);

        return attempt;
    }

    /// <summary>An attempt whose call window has just closed with no call.</summary>
    private Attempt AwaitingReason()
    {
        var attempt = ImageHidden();

        clock.Advance(AttemptRules.CallTime + AttemptRules.CallTolerance + TimeSpan.FromMilliseconds(1));
        AttemptRules.Evaluate(attempt, Now);

        return attempt;
    }

    [Test]
    public void ReadyIssuesTheImage()
    {
        var attempt = Reading();

        clock.Advance(TimeSpan.FromSeconds(40));

        Assert.That(AttemptRules.Ready(attempt, Now), Is.Null);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.ImageIssued));
        Assert.That(attempt.ReadyAt, Is.EqualTo(Now));
        Assert.That(attempt.LastActivityAt, Is.EqualTo(Now));
    }

    [Test]
    public void ServingTheImageDoesNotStartTheDisplayTime()
    {
        var attempt = ImageIssued();

        clock.Advance(TimeSpan.FromMilliseconds(300));

        Assert.That(AttemptRules.ImageServed(attempt, Now), Is.Null);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.ImageServed));
        Assert.That(attempt.ImageServedAt, Is.EqualTo(Now));
        Assert.That(attempt.ImageShownAt, Is.Null);
        Assert.That(attempt.ImageHiddenAt, Is.Null);
    }

    [Test]
    public void TheClientReportingTheImageRenderedShowsItForTheDisplayTime()
    {
        var attempt = ImageServed();

        clock.Advance(AttemptRules.RenderGrace - TimeSpan.FromMilliseconds(1));

        Assert.That(AttemptRules.ImageRendered(attempt, Now), Is.Null);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.ImageShown));
        Assert.That(attempt.ImageShownAt, Is.EqualTo(Now));
        Assert.That(attempt.ImageHiddenAt, Is.EqualTo(Now.AddMilliseconds(DisplayTimeMs)));
    }

    [Test]
    public void WithoutAReportTheImageCountsAsShownWhenTheRenderGraceEnds()
    {
        var attempt = ImageServed();
        var shownAt = Now + AttemptRules.RenderGrace;

        clock.Advance(AttemptRules.RenderGrace - TimeSpan.FromMilliseconds(1));

        Assert.That(AttemptRules.Evaluate(attempt, Now), Is.False);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.ImageServed));

        clock.Advance(TimeSpan.FromMilliseconds(1));

        Assert.That(AttemptRules.Evaluate(attempt, Now), Is.True);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.ImageShown));
        Assert.That(attempt.ImageShownAt, Is.EqualTo(shownAt));
        Assert.That(attempt.ImageHiddenAt, Is.EqualTo(shownAt.AddMilliseconds(DisplayTimeMs)));
    }

    [Test]
    public void AReportAfterTheRenderGraceEndsIsRefusedAndKeepsTheGraceEndAsTheShownTime()
    {
        var attempt = ImageServed();
        var shownAt = Now + AttemptRules.RenderGrace;

        clock.Advance(AttemptRules.RenderGrace + TimeSpan.FromMilliseconds(100));

        Assert.That(AttemptRules.ImageRendered(attempt, Now), Is.EqualTo(AttemptRefusal.OutOfOrder));
        Assert.That(attempt.ImageShownAt, Is.EqualTo(shownAt));
    }

    [Test]
    public void ACallWhileTheServedImageAwaitsItsReportIsRefused()
    {
        var attempt = ImageServed();

        Assert.That(AttemptRules.Call(attempt, Decision.Shoot, Now), Is.EqualTo(AttemptRefusal.OutOfOrder));
        Assert.That(attempt.State, Is.EqualTo(AttemptState.ImageServed));
    }

    [Test]
    public void AnImageCannotBeReportedRenderedBeforeItIsServed()
    {
        var attempt = ImageIssued();

        Assert.That(AttemptRules.ImageRendered(attempt, Now), Is.EqualTo(AttemptRefusal.OutOfOrder));
        Assert.That(attempt.State, Is.EqualTo(AttemptState.ImageIssued));
    }

    [Test]
    public void ACallAfterTheImageHidesMovesToReasoning()
    {
        var attempt = ImageHidden();

        clock.Advance(TimeSpan.FromSeconds(2));

        Assert.That(AttemptRules.Call(attempt, Decision.NoShoot, Now), Is.Null);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.Reasoning));
        Assert.That(attempt.Decision, Is.EqualTo(Decision.NoShoot));
        Assert.That(attempt.CallAt, Is.EqualTo(Now));
    }

    [Test]
    public void SubmittingReasoningEndsTheAttemptAsSubmitted()
    {
        var attempt = Reasoning();

        clock.Advance(TimeSpan.FromSeconds(90));

        Assert.That(AttemptRules.SubmitReasoning(attempt, $"  {ValidReasoning}\n", Now), Is.Null);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.Submitted));
        Assert.That(attempt.Reasoning, Is.EqualTo(ValidReasoning));
        Assert.That(attempt.EndedAt, Is.EqualTo(Now));
    }

    [TestCase(5999)]
    [TestCase(6000)]
    public void ACallWithinFiveSecondsPlusTheToleranceIsInTime(int msAfterHide)
    {
        var attempt = ImageHidden();

        clock.Advance(TimeSpan.FromMilliseconds(msAfterHide));

        Assert.That(AttemptRules.Call(attempt, Decision.Shoot, Now), Is.Null);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.Reasoning));
    }

    [Test]
    public void ACallAfterTheWindowClosesIsRefusedAndTheAttemptAwaitsItsReason()
    {
        var attempt = ImageHidden();

        clock.Advance(TimeSpan.FromMilliseconds(6001));

        Assert.That(AttemptRules.Call(attempt, Decision.Shoot, Now), Is.EqualTo(AttemptRefusal.CallWindowClosed));
        Assert.That(attempt.State, Is.EqualTo(AttemptState.AwaitingReason));
        Assert.That(attempt.Decision, Is.Null);
    }

    [Test]
    public void ACallWhileTheImageIsShownIsRefused()
    {
        var attempt = ImageShown();

        clock.Advance(TimeSpan.FromMilliseconds(DisplayTimeMs - 1));

        var lastActivityAt = attempt.LastActivityAt;

        Assert.That(AttemptRules.Call(attempt, Decision.Shoot, Now), Is.EqualTo(AttemptRefusal.ImageNotHidden));
        Assert.That(attempt.State, Is.EqualTo(AttemptState.ImageShown));
        Assert.That(attempt.LastActivityAt, Is.EqualTo(lastActivityAt));
    }

    [Test]
    public void TheCallWindowClosesWithoutAnyRequest()
    {
        var attempt = ImageHidden();

        clock.Advance(TimeSpan.FromMilliseconds(6000));

        Assert.That(AttemptRules.Evaluate(attempt, Now), Is.False);

        clock.Advance(TimeSpan.FromMilliseconds(1));

        Assert.That(AttemptRules.Evaluate(attempt, Now), Is.True);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.AwaitingReason));
    }

    [Test]
    public void PickingAReasonSubmitsANoDecision()
    {
        var attempt = AwaitingReason();

        clock.Advance(TimeSpan.FromSeconds(8));

        Assert.That(AttemptRules.SubmitNoDecision(attempt, NoDecisionReason.Hesitation, null, Now), Is.Null);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.NoDecisionSubmitted));
        Assert.That(attempt.NoDecisionReason, Is.EqualTo(NoDecisionReason.Hesitation));
        Assert.That(attempt.NoDecisionRecordedBySystem, Is.False);
        Assert.That(attempt.Reasoning, Is.Null);
        Assert.That(attempt.EndedAt, Is.EqualTo(Now));
    }

    [Test]
    public void OtherIsSubmittedWithItsTrimmedText()
    {
        var attempt = AwaitingReason();

        Assert.That(AttemptRules.SubmitNoDecision(attempt, NoDecisionReason.Other, " Glare on the screen ", Now), Is.Null);
        Assert.That(attempt.NoDecisionOtherText, Is.EqualTo("Glare on the screen"));
    }

    [Test]
    public void ANoDecisionWithInvalidTextIsRefusedAndLeftAtThePicker()
    {
        var attempt = AwaitingReason();

        Assert.That(
            AttemptRules.SubmitNoDecision(attempt, NoDecisionReason.Other, " ", Now),
            Is.EqualTo(AttemptRefusal.OtherTextMissing));
        Assert.That(attempt.State, Is.EqualTo(AttemptState.AwaitingReason));
        Assert.That(attempt.NoDecisionReason, Is.Null);
    }

    [Test]
    public void ReasoningIsNotTakenForANoDecision()
    {
        var attempt = AwaitingReason();

        Assert.That(AttemptRules.SubmitReasoning(attempt, ValidReasoning, Now), Is.EqualTo(AttemptRefusal.OutOfOrder));
        Assert.That(attempt.State, Is.EqualTo(AttemptState.AwaitingReason));
    }

    [Test]
    public void ANoDecisionIsTakenOnceTheTraineesFiveSecondsRunOutEvenWhileTheToleranceRuns()
    {
        var attempt = ImageHidden();

        clock.Advance(AttemptRules.CallTime);

        Assert.That(AttemptRules.SubmitNoDecision(attempt, NoDecisionReason.Pace, null, Now), Is.Null);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.NoDecisionSubmitted));
    }

    [Test]
    public void ANoDecisionBeforeTheTraineesFiveSecondsRunOutIsRefused()
    {
        var attempt = ImageHidden();

        clock.Advance(AttemptRules.CallTime - TimeSpan.FromMilliseconds(1));

        Assert.That(
            AttemptRules.SubmitNoDecision(attempt, NoDecisionReason.Pace, null, Now),
            Is.EqualTo(AttemptRefusal.OutOfOrder));
        Assert.That(attempt.State, Is.EqualTo(AttemptState.ImageShown));
    }

    private Attempt AttemptAt(AttemptState state) =>
        state switch
        {
            AttemptState.Reading => Reading(),
            AttemptState.ImageIssued => ImageIssued(),
            AttemptState.Reasoning => Reasoning(),
            _ => throw new ArgumentOutOfRangeException(nameof(state)),
        };

    [Test]
    public void FiveMinutesOfInactivityAbandonsTheAttempt(
        [Values(AttemptState.Reading, AttemptState.ImageIssued, AttemptState.Reasoning)] AttemptState state)
    {
        var attempt = AttemptAt(state);
        var limit = attempt.LastActivityAt + AttemptRules.InactivityLimit;

        clock.Advance(AttemptRules.InactivityLimit - TimeSpan.FromSeconds(1));

        Assert.That(AttemptRules.Evaluate(attempt, Now), Is.False);
        Assert.That(attempt.State, Is.EqualTo(state));

        clock.Advance(TimeSpan.FromSeconds(1));

        Assert.That(AttemptRules.Evaluate(attempt, Now), Is.True);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.Abandoned));
        Assert.That(attempt.EndedAt, Is.EqualTo(limit));
    }

    [Test]
    public void FiveMinutesOfInactivityWhileAnImageIsShownAbandonsTheAttempt()
    {
        var attempt = ImageIssued();

        attempt.DisplayTimeMs = (int)TimeSpan.FromMinutes(6).TotalMilliseconds;
        AttemptRules.ImageServed(attempt, Now);
        AttemptRules.ImageRendered(attempt, Now);
        clock.Advance(AttemptRules.InactivityLimit - TimeSpan.FromSeconds(1));

        Assert.That(AttemptRules.Evaluate(attempt, Now), Is.False);

        clock.Advance(TimeSpan.FromSeconds(1));

        Assert.That(AttemptRules.Evaluate(attempt, Now), Is.True);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.Abandoned));
    }

    [Test]
    public void FiveMinutesOfInactivityAtThePickerRecordsTheDistractionReason()
    {
        var attempt = AwaitingReason();
        var windowClosed = attempt.ImageHiddenAt + AttemptRules.CallTime + AttemptRules.CallTolerance;

        clock.Advance(AttemptRules.InactivityLimit - TimeSpan.FromSeconds(1));

        Assert.That(AttemptRules.Evaluate(attempt, Now), Is.False);

        clock.Advance(TimeSpan.FromSeconds(1));

        Assert.That(AttemptRules.Evaluate(attempt, Now), Is.True);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.NoDecisionSubmitted));
        Assert.That(attempt.NoDecisionReason, Is.EqualTo(NoDecisionReason.Distraction));
        Assert.That(attempt.NoDecisionRecordedBySystem, Is.True);
        Assert.That(attempt.EndedAt, Is.EqualTo(windowClosed + AttemptRules.InactivityLimit));
    }

    [Test]
    public void AWindowThatClosedAndFiveMinutesThatPassedUnseenRecordTheDistractionReason()
    {
        var attempt = ImageHidden();
        var windowClosed = Now + AttemptRules.CallTime + AttemptRules.CallTolerance;

        clock.Advance(TimeSpan.FromHours(2));

        Assert.That(AttemptRules.Evaluate(attempt, Now), Is.True);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.NoDecisionSubmitted));
        Assert.That(attempt.NoDecisionReason, Is.EqualTo(NoDecisionReason.Distraction));
        Assert.That(attempt.NoDecisionRecordedBySystem, Is.True);
        Assert.That(attempt.EndedAt, Is.EqualTo(windowClosed + AttemptRules.InactivityLimit));
    }

    [Test]
    public void AWindowThatClosedUnseenLessThanFiveMinutesAgoAwaitsItsReason()
    {
        var attempt = ImageHidden();

        clock.Advance(
            AttemptRules.CallTime +
            AttemptRules.CallTolerance +
            AttemptRules.InactivityLimit -
            TimeSpan.FromSeconds(1));

        Assert.That(AttemptRules.Evaluate(attempt, Now), Is.True);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.AwaitingReason));
    }

    [Test]
    public void ActivityAtThePickerRestartsItsInactivityLimit()
    {
        var attempt = AwaitingReason();

        clock.Advance(TimeSpan.FromMinutes(4));
        AttemptRules.Activity(attempt, Now);
        clock.Advance(AttemptRules.InactivityLimit - TimeSpan.FromSeconds(1));

        Assert.That(AttemptRules.Evaluate(attempt, Now), Is.False);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.AwaitingReason));
    }

    [Test]
    public void ActivityRestartsTheInactivityLimit()
    {
        var attempt = Reasoning();

        clock.Advance(TimeSpan.FromMinutes(4));

        Assert.That(AttemptRules.Activity(attempt, Now), Is.Null);

        clock.Advance(AttemptRules.InactivityLimit - TimeSpan.FromSeconds(1));

        Assert.That(AttemptRules.Evaluate(attempt, Now), Is.False);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.Reasoning));
    }

    [Test]
    public void ActivityIsRefusedOnceTheAttemptIsAbandoned()
    {
        var attempt = Reading();

        clock.Advance(AttemptRules.InactivityLimit);

        Assert.That(AttemptRules.Activity(attempt, Now), Is.EqualTo(AttemptRefusal.AttemptEnded));
        Assert.That(attempt.State, Is.EqualTo(AttemptState.Abandoned));
    }

    [Test]
    public void LeavingBeforeTheCallWindowClosesAbandonsTheAttempt(
        [Values(AttemptState.Reading, AttemptState.ImageIssued, AttemptState.Reasoning)] AttemptState state)
    {
        var attempt = AttemptAt(state);

        clock.Advance(TimeSpan.FromSeconds(3));

        Assert.That(AttemptRules.Leave(attempt, Now), Is.Null);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.Abandoned));
        Assert.That(attempt.EndedAt, Is.EqualTo(Now));
    }

    [Test]
    public void LeavingWhileTheImageIsShownAbandonsTheAttempt()
    {
        var attempt = ImageShown();

        clock.Advance(TimeSpan.FromMilliseconds(DisplayTimeMs - 1));

        Assert.That(AttemptRules.Leave(attempt, Now), Is.Null);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.Abandoned));
        Assert.That(attempt.EndedAt, Is.EqualTo(Now));
    }

    [TestCase(0)]
    [TestCase(4999)]
    public void LeavingBeforeThePickerIsShownAbandonsTheAttempt(int msAfterHide)
    {
        var attempt = ImageHidden();

        clock.Advance(TimeSpan.FromMilliseconds(msAfterHide));

        Assert.That(AttemptRules.Leave(attempt, Now), Is.Null);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.Abandoned));
    }

    [TestCase(5000)]
    [TestCase(5500)]
    [TestCase(6000)]
    public void LeavingWhileThePickerIsShownDuringTheToleranceRecordsTheDistractionReason(int msAfterHide)
    {
        var attempt = ImageHidden();

        clock.Advance(TimeSpan.FromMilliseconds(msAfterHide));

        Assert.That(AttemptRules.Leave(attempt, Now), Is.Null);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.NoDecisionSubmitted));
        Assert.That(attempt.NoDecisionReason, Is.EqualTo(NoDecisionReason.Distraction));
        Assert.That(attempt.NoDecisionRecordedBySystem, Is.True);
        Assert.That(attempt.EndedAt, Is.EqualTo(Now));
    }

    [Test]
    public void LeavingAfterTheCallWindowClosesRecordsTheDistractionReason()
    {
        var attempt = AwaitingReason();

        clock.Advance(TimeSpan.FromSeconds(10));

        Assert.That(AttemptRules.Leave(attempt, Now), Is.Null);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.NoDecisionSubmitted));
        Assert.That(attempt.NoDecisionReason, Is.EqualTo(NoDecisionReason.Distraction));
        Assert.That(attempt.NoDecisionRecordedBySystem, Is.True);
        Assert.That(attempt.EndedAt, Is.EqualTo(Now));
    }

    [Test]
    public void LeavingJustAfterTheCallWindowClosesUnseenRecordsTheDistractionReason()
    {
        var attempt = ImageHidden();

        clock.Advance(TimeSpan.FromMilliseconds(6001));

        Assert.That(AttemptRules.Leave(attempt, Now), Is.Null);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.NoDecisionSubmitted));
        Assert.That(attempt.NoDecisionReason, Is.EqualTo(NoDecisionReason.Distraction));
    }

    private static readonly Func<Attempt, DateTimeOffset, AttemptRefusal?>[] Steps =
    [
        AttemptRules.Ready,
        AttemptRules.ImageServed,
        AttemptRules.ImageRendered,
        (attempt, now) => AttemptRules.Call(attempt, Decision.Shoot, now),
        (attempt, now) => AttemptRules.SubmitReasoning(attempt, ValidReasoning, now),
        (attempt, now) => AttemptRules.SubmitNoDecision(attempt, NoDecisionReason.Pace, null, now),
        AttemptRules.Activity,
        AttemptRules.Leave,
    ];

    private Attempt Ended(AttemptState state)
    {
        switch (state)
        {
            case AttemptState.Submitted:
                var submitted = Reasoning();

                AttemptRules.SubmitReasoning(submitted, ValidReasoning, Now);

                return submitted;

            case AttemptState.NoDecisionSubmitted:
                var noDecision = AwaitingReason();

                AttemptRules.SubmitNoDecision(noDecision, NoDecisionReason.Pace, null, Now);

                return noDecision;

            default:
                var abandoned = ImageIssued();

                AttemptRules.Leave(abandoned, Now);

                return abandoned;
        }
    }

    [Test]
    public void NothingMoreHappensToAnEndedAttempt(
        [Values(AttemptState.Submitted, AttemptState.NoDecisionSubmitted, AttemptState.Abandoned)] AttemptState state,
        [ValueSource(nameof(Steps))] Func<Attempt, DateTimeOffset, AttemptRefusal?> step)
    {
        var attempt = Ended(state);
        var endedAt = attempt.EndedAt;
        var lastActivityAt = attempt.LastActivityAt;

        clock.Advance(TimeSpan.FromSeconds(1));

        Assert.That(step(attempt, Now), Is.EqualTo(AttemptRefusal.AttemptEnded));
        Assert.That(attempt.State, Is.EqualTo(state));
        Assert.That(attempt.EndedAt, Is.EqualTo(endedAt));
        Assert.That(attempt.LastActivityAt, Is.EqualTo(lastActivityAt));

        clock.Advance(TimeSpan.FromHours(1));

        Assert.That(AttemptRules.Evaluate(attempt, Now), Is.False);
    }

    [Test]
    public void SubmittingBeforeReadyIsRefused()
    {
        var attempt = Reading();

        Assert.That(AttemptRules.SubmitReasoning(attempt, ValidReasoning, Now), Is.EqualTo(AttemptRefusal.OutOfOrder));
        Assert.That(
            AttemptRules.SubmitNoDecision(attempt, NoDecisionReason.Pace, null, Now),
            Is.EqualTo(AttemptRefusal.OutOfOrder));
        Assert.That(attempt.State, Is.EqualTo(AttemptState.Reading));
    }

    [Test]
    public void ACallBeforeTheImageIsServedIsRefused()
    {
        var attempt = ImageIssued();

        Assert.That(AttemptRules.Call(attempt, Decision.Shoot, Now), Is.EqualTo(AttemptRefusal.OutOfOrder));
        Assert.That(attempt.State, Is.EqualTo(AttemptState.ImageIssued));
    }

    [Test]
    public void TheImageIsRenderedOnlyOnce()
    {
        var attempt = ImageShown();
        var hiddenAt = attempt.ImageHiddenAt;

        clock.Advance(TimeSpan.FromMilliseconds(200));

        Assert.That(AttemptRules.ImageRendered(attempt, Now), Is.EqualTo(AttemptRefusal.OutOfOrder));
        Assert.That(AttemptRules.ImageServed(attempt, Now), Is.EqualTo(AttemptRefusal.OutOfOrder));
        Assert.That(attempt.ImageHiddenAt, Is.EqualTo(hiddenAt));
    }

    [Test]
    public void ASecondCallIsRefused()
    {
        var attempt = Reasoning();

        Assert.That(AttemptRules.Call(attempt, Decision.NoShoot, Now), Is.EqualTo(AttemptRefusal.OutOfOrder));
        Assert.That(attempt.Decision, Is.EqualTo(Decision.Shoot));
    }

    [Test]
    public void ReasoningWithInvalidTextIsRefusedAndLeftOpen()
    {
        var attempt = Reasoning();

        Assert.That(AttemptRules.SubmitReasoning(attempt, "Too short", Now), Is.EqualTo(AttemptRefusal.ReasoningTooShort));
        Assert.That(attempt.State, Is.EqualTo(AttemptState.Reasoning));
        Assert.That(attempt.Reasoning, Is.Null);
    }

    [Test]
    public void ACallWhileAlreadyAtThePickerIsRefusedAsClosed()
    {
        var attempt = AwaitingReason();

        Assert.That(AttemptRules.Call(attempt, Decision.Shoot, Now), Is.EqualTo(AttemptRefusal.CallWindowClosed));
        Assert.That(attempt.State, Is.EqualTo(AttemptState.AwaitingReason));
        Assert.That(attempt.Decision, Is.Null);
    }

    [Test]
    public void ActivityAtThePickerMovesTheDistractionDeadlineToFiveMinutesAfterIt()
    {
        var attempt = AwaitingReason();

        clock.Advance(TimeSpan.FromMinutes(4));
        AttemptRules.Activity(attempt, Now);

        var limit = Now + AttemptRules.InactivityLimit;

        clock.Advance(AttemptRules.InactivityLimit - TimeSpan.FromMilliseconds(1));

        Assert.That(AttemptRules.Evaluate(attempt, Now), Is.False);

        clock.Advance(TimeSpan.FromMilliseconds(1));

        Assert.That(AttemptRules.Evaluate(attempt, Now), Is.True);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.NoDecisionSubmitted));
        Assert.That(attempt.EndedAt, Is.EqualTo(limit));
    }

    [Test]
    public void InactivityEndingExactlyWhenTheCallWindowClosesAbandonsTheAttempt()
    {
        var attempt = ImageIssued();

        attempt.DisplayTimeMs = (int)(AttemptRules.InactivityLimit - AttemptRules.CallTime - AttemptRules.CallTolerance)
            .TotalMilliseconds;
        AttemptRules.ImageServed(attempt, Now);
        AttemptRules.ImageRendered(attempt, Now);

        var limit = attempt.LastActivityAt + AttemptRules.InactivityLimit;

        clock.Advance(AttemptRules.InactivityLimit);

        Assert.That(AttemptRules.Evaluate(attempt, Now), Is.True);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.Abandoned));
        Assert.That(attempt.EndedAt, Is.EqualTo(limit));
    }

    [Test]
    public void InactivityEndingJustAfterTheCallWindowClosedAwaitsTheReason()
    {
        var attempt = ImageIssued();

        attempt.DisplayTimeMs = (int)(AttemptRules.InactivityLimit - AttemptRules.CallTime - AttemptRules.CallTolerance)
            .TotalMilliseconds - 1;
        AttemptRules.ImageServed(attempt, Now);
        AttemptRules.ImageRendered(attempt, Now);
        clock.Advance(AttemptRules.InactivityLimit);

        Assert.That(AttemptRules.Evaluate(attempt, Now), Is.True);
        Assert.That(attempt.State, Is.EqualTo(AttemptState.AwaitingReason));
    }
}
