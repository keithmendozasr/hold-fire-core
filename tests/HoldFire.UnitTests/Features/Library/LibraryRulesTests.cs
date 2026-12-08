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
}
