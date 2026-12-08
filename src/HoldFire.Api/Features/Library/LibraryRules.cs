using HoldFire.Api.Features.Attempts;

namespace HoldFire.Api.Features.Library;

/// <summary>A scheduling of a published scenario, as the library rules read it.</summary>
public sealed record ScheduledRelease(
    Guid SchedulingId,
    Guid ScenarioId,
    string Title,
    DateOnly ReleaseDate);

public sealed record LibraryScheduling(
    Guid SchedulingId,
    Guid ScenarioId,
    DateOnly ReleaseDate,
    bool Done,
    bool CanStart);

public sealed record LibraryScenario(
    Guid ScenarioId,
    string Title,
    bool Done,
    IReadOnlyList<LibraryScheduling> Schedulings);

/// <summary>
/// One trainee's library: the live scenarios, newest release first, each with its released schedulings; the
/// current-cycle scheduling; and whether replays are open.
/// </summary>
public sealed record TraineeLibrary(
    LibraryScheduling? CurrentCycle,
    bool ReplaysOpen,
    IReadOnlyList<LibraryScenario> Scenarios)
{
    /// <summary>
    /// The kind an attempt started now at the scheduling would be: scheduled for the current cycle until the trainee
    /// has done it, a replay after that. Null when the trainee cannot start it.
    /// </summary>
    public AttemptKind? KindToStart(Guid schedulingId)
    {
        var scheduling = Scenarios
            .SelectMany(scenario => scenario.Schedulings)
            .SingleOrDefault(s => s.SchedulingId == schedulingId);

        if (scheduling is not { CanStart: true })
        {
            return null;
        }

        return scheduling == CurrentCycle && !scheduling.Done ? AttemptKind.Scheduled : AttemptKind.Replay;
    }
}

/// <summary>The library rules (PRD 0004 UF3.1 to UF3.5). Pure: the caller passes the stored data and the clock in.</summary>
public static class LibraryRules
{
    /// <summary>Release dates and "today" are read in US Eastern time (UF3.3).</summary>
    public static readonly TimeZoneInfo Eastern = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    /// <summary>An attempt in one of these states marks its scheduling done; an abandoned one does not (UF3.2).</summary>
    public static readonly AttemptState[] DoneStates =
    [
        AttemptState.Submitted,
        AttemptState.NoDecisionSubmitted,
    ];

    public static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, Eastern).DateTime);

    /// <summary>
    /// Builds a trainee's library from the published scenarios' schedulings and the schedulings the trainee has done.
    /// <list type="bullet">
    /// <item>A scheduling is listed once its release date has arrived; a scenario is live once one of its schedulings is (UF3.1).</item>
    /// <item>The current cycle is the scheduling with the latest release date on or before today, ties broken by
    /// scheduling ID so the choice is stable. A rerun is a new scheduling, so it becomes current from its date (UF3.3, UF3.5).</item>
    /// <item>A scenario is done when its latest released scheduling is done, so a rerun is not done until the trainee does it (UF3.2).</item>
    /// <item>Once the current cycle is done, every listed scheduling can be replayed, the current one included (UF3.4).</item>
    /// </list>
    /// </summary>
    public static TraineeLibrary Build(
        IEnumerable<ScheduledRelease> published,
        IReadOnlySet<Guid> doneSchedulingIds,
        DateOnly today)
    {
        var released = published
            .Where(release => release.ReleaseDate <= today)
            .OrderByDescending(release => release.ReleaseDate)
            .ThenByDescending(release => release.SchedulingId)
            .ToList();
        var current = released.FirstOrDefault();
        var replaysOpen = current is not null && doneSchedulingIds.Contains(current.SchedulingId);

        LibraryScheduling ToScheduling(ScheduledRelease release) =>
            new(
                release.SchedulingId,
                release.ScenarioId,
                release.ReleaseDate,
                doneSchedulingIds.Contains(release.SchedulingId),
                replaysOpen || release == current);

        var schedulings = released.ToDictionary(release => release, ToScheduling);
        var scenarios = released
            .GroupBy(release => release.ScenarioId)
            .Select(group =>
            {
                var scenarioSchedulings = group
                    .Select(release => schedulings[release])
                    .ToList();

                return new LibraryScenario(group.Key, group.First().Title, scenarioSchedulings[0].Done, scenarioSchedulings);
            })
            .ToList();

        return new TraineeLibrary(current is null ? null : schedulings[current], replaysOpen, scenarios);
    }
}
