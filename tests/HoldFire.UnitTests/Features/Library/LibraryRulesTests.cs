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
}
