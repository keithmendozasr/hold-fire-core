using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Features.Library;

namespace HoldFire.UnitTests.Features.Library;

[TestFixture]
public class LibraryRulesTests
{
    private static readonly Guid Scenario1 = Guid.Parse("00000000-0000-0000-0000-000000000001");

    private static readonly Guid Scenario2 = Guid.Parse("00000000-0000-0000-0000-000000000002");

    /// <summary>The PRD's example: scenario 1 scheduled for 2026-11-30, scenario 2 for 2026-12-18 (UF3.3).</summary>
    private static readonly ScheduledRelease First = Release(Scenario1, 1, new DateOnly(2026, 11, 30));

    private static readonly ScheduledRelease Second = Release(Scenario2, 2, new DateOnly(2026, 12, 18));

    private static ScheduledRelease Release(
        Guid scenarioId,
        int scheduling,
        DateOnly releaseDate) =>
        new(Guid.Parse($"00000000-0000-0000-0001-{scheduling:D12}"), scenarioId, $"Scenario {scenarioId}", releaseDate);

    private static TraineeLibrary Build(
        DateOnly today,
        IEnumerable<ScheduledRelease> releases,
        params ScheduledRelease[] done) =>
        LibraryRules.Build(releases, done.Select(release => release.SchedulingId).ToHashSet(), today);

    // EST is UTC-5 and EDT UTC-4. DST ended 2026-11-01 at 02:00 EDT and starts 2027-03-14 at 02:00 EST.
    [TestCase("2026-12-14T04:59:00Z", "2026-12-13", TestName = "23:59 EST is still the day before")]
    [TestCase("2026-12-14T05:00:00Z", "2026-12-14", TestName = "00:00 EST starts the day")]
    [TestCase("2026-11-01T03:59:00Z", "2026-10-31", TestName = "23:59 EDT before DST ends")]
    [TestCase("2026-11-01T04:00:00Z", "2026-11-01", TestName = "00:00 EDT on the day DST ends")]
    [TestCase("2026-11-02T04:59:00Z", "2026-11-01", TestName = "23:59 EST after DST ends")]
    [TestCase("2026-11-02T05:00:00Z", "2026-11-02", TestName = "00:00 EST the day after DST ends")]
    [TestCase("2027-03-14T04:59:00Z", "2027-03-13", TestName = "23:59 EST before DST starts")]
    [TestCase("2027-03-14T05:00:00Z", "2027-03-14", TestName = "00:00 EST on the day DST starts")]
    [TestCase("2027-03-15T03:59:00Z", "2027-03-14", TestName = "23:59 EDT after DST starts")]
    [TestCase("2027-03-15T04:00:00Z", "2027-03-15", TestName = "00:00 EDT the day after DST starts")]
    public void TodayIsTheDateInUsEastern(
        string utc,
        string expected) =>
        Assert.That(LibraryRules.Today(DateTimeOffset.Parse(utc)), Is.EqualTo(DateOnly.Parse(expected)));

    [Test]
    public void NothingIsCurrentOrListedBeforeTheFirstRelease()
    {
        var library = Build(new DateOnly(2026, 11, 29), [First, Second]);

        Assert.That(library.CurrentCycle, Is.Null);
        Assert.That(library.Scenarios, Is.Empty);
    }

    [TestCase("2026-11-30", 1, TestName = "The first scenario is current on its release date")]
    [TestCase("2026-12-14", 1, TestName = "The first scenario stays current between release dates")]
    [TestCase("2026-12-17", 1, TestName = "The first scenario is current the day before the next release")]
    [TestCase("2026-12-18", 2, TestName = "The second scenario is current from its release date")]
    [TestCase("2027-01-05", 2, TestName = "The last scenario stays current after its release date")]
    public void TheCurrentCycleIsTheLatestReleaseOnOrBeforeToday(
        string today,
        int expectedScheduling)
    {
        var expected = expectedScheduling == 1 ? First : Second;

        var library = Build(DateOnly.Parse(today), [First, Second]);

        Assert.That(library.CurrentCycle?.SchedulingId, Is.EqualTo(expected.SchedulingId));
    }

    [Test]
    public void OnlyReleasedSchedulingsAreListed()
    {
        var library = Build(new DateOnly(2026, 12, 14), [First, Second]);

        Assert.That(library.Scenarios.Select(scenario => scenario.ScenarioId), Is.EqualTo(new[] { Scenario1 }));
    }

    [Test]
    public void ARerunIsCurrentFromItsNewReleaseDate()
    {
        var rerun = Release(Scenario1, 3, new DateOnly(2027, 1, 11));

        var before = Build(new DateOnly(2027, 1, 10), [First, Second, rerun]);
        var after = Build(new DateOnly(2027, 1, 11), [First, Second, rerun]);

        Assert.That(before.CurrentCycle?.SchedulingId, Is.EqualTo(Second.SchedulingId));
        Assert.That(after.CurrentCycle?.SchedulingId, Is.EqualTo(rerun.SchedulingId));
        Assert.That(
            after.Scenarios.Select(scenario => scenario.ScenarioId),
            Is.EqualTo(new[] { Scenario1, Scenario2 }),
            "Scenarios are listed newest release first.");
        Assert.That(
            after.Scenarios[0].Schedulings.Select(s => s.SchedulingId),
            Is.EqualTo(new[] { rerun.SchedulingId, First.SchedulingId }));
    }

    [Test]
    public void SchedulingsReleasedTheSameDayHaveAStableCurrentCycle()
    {
        var sameDay = Release(Scenario2, 2, First.ReleaseDate);

        var library = Build(First.ReleaseDate, [First, sameDay]);
        var reversed = Build(First.ReleaseDate, [sameDay, First]);

        Assert.That(library.CurrentCycle?.SchedulingId, Is.EqualTo(reversed.CurrentCycle?.SchedulingId));
    }

    [TestCase(AttemptState.Submitted, true)]
    [TestCase(AttemptState.NoDecisionSubmitted, true)]
    [TestCase(AttemptState.Abandoned, false)]
    [TestCase(AttemptState.Reading, false)]
    [TestCase(AttemptState.ImageIssued, false)]
    [TestCase(AttemptState.ImageShown, false)]
    [TestCase(AttemptState.Reasoning, false)]
    [TestCase(AttemptState.AwaitingReason, false)]
    public void OnlyASubmittedAttemptOrANoDecisionMarksItsSchedulingDone(
        AttemptState state,
        bool done) =>
        Assert.That(LibraryRules.DoneStates.Contains(state), Is.EqualTo(done));

    [Test]
    public void DoneIsMarkedPerScheduling()
    {
        var library = Build(new DateOnly(2026, 12, 20), [First, Second], First);

        Assert.That(library.Scenarios.Single(s => s.ScenarioId == Scenario1).Done, Is.True);
        Assert.That(library.Scenarios.Single(s => s.ScenarioId == Scenario2).Done, Is.False);
        Assert.That(library.CurrentCycle?.Done, Is.False);
    }

    [Test]
    public void AScenarioScheduledAgainIsNotDoneUntilTheTraineeDoesTheRerun()
    {
        var rerun = Release(Scenario1, 3, new DateOnly(2027, 1, 11));

        var notYet = Build(rerun.ReleaseDate, [First, Second, rerun], First);
        var done = Build(rerun.ReleaseDate, [First, Second, rerun], First, rerun);

        Assert.That(notYet.Scenarios[0].Done, Is.False);
        Assert.That(notYet.Scenarios[0].Schedulings.Single(s => s.SchedulingId == First.SchedulingId).Done, Is.True);
        Assert.That(done.Scenarios[0].Done, Is.True);
    }

    [Test]
    public void OnlyTheCurrentCycleCanBeStartedUntilItIsDone()
    {
        var library = Build(new DateOnly(2026, 12, 20), [First, Second]);

        Assert.That(library.ReplaysOpen, Is.False);
        Assert.That(library.KindToStart(Second.SchedulingId), Is.EqualTo(AttemptKind.Scheduled));
        Assert.That(library.KindToStart(First.SchedulingId), Is.Null);
    }

    [Test]
    public void OnceTheCurrentCycleIsDoneEveryReleasedSchedulingCanBeReplayed()
    {
        var library = Build(new DateOnly(2026, 12, 20), [First, Second], Second);

        Assert.That(library.ReplaysOpen, Is.True);
        Assert.That(library.KindToStart(Second.SchedulingId), Is.EqualTo(AttemptKind.Replay));
        Assert.That(library.KindToStart(First.SchedulingId), Is.EqualTo(AttemptKind.Replay));
    }

    [Test]
    public void DoingAnEarlierSchedulingDoesNotOpenReplays()
    {
        var library = Build(new DateOnly(2026, 12, 20), [First, Second], First);

        Assert.That(library.ReplaysOpen, Is.False);
        Assert.That(library.KindToStart(First.SchedulingId), Is.Null);
    }

    [Test]
    public void ARerunsEarlierSchedulingsCanBeReplayedOnceTheRerunIsDone()
    {
        var rerun = Release(Scenario1, 3, new DateOnly(2027, 1, 11));

        var notYet = Build(rerun.ReleaseDate, [First, Second, rerun], First);
        var done = Build(rerun.ReleaseDate, [First, Second, rerun], First, rerun);

        Assert.That(notYet.KindToStart(rerun.SchedulingId), Is.EqualTo(AttemptKind.Scheduled));
        Assert.That(done.KindToStart(First.SchedulingId), Is.EqualTo(AttemptKind.Replay));
    }

    [Test]
    public void AnUnreleasedSchedulingCannotBeStarted()
    {
        var library = Build(new DateOnly(2026, 12, 14), [First, Second], First);

        Assert.That(library.KindToStart(Second.SchedulingId), Is.Null);
    }
}
