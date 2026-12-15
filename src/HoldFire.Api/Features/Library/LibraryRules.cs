using HoldFire.Api.Features.Attempts;

namespace HoldFire.Api.Features.Library;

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

public sealed record TraineeLibrary(
    LibraryScheduling? CurrentCycle,
    bool ReplaysOpen,
    IReadOnlyList<LibraryScenario> Scenarios)
{
    /// <summary>Null when the trainee cannot start the scheduling, which the endpoint reports as a refusal.</summary>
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

/// <summary>Pure: the caller passes the stored data and the clock in.</summary>
public static class LibraryRules
{
    /// <summary>Fixed to Eastern so the release day turns over at the same moment for every trainee (UF3.3).</summary>
    public static readonly TimeZoneInfo Eastern = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    /// <summary>Abandoned is left out on purpose: an abandoned attempt does not make its scheduling done (UF3.2).</summary>
    public static readonly AttemptState[] DoneStates =
    [
        AttemptState.Submitted,
        AttemptState.NoDecisionSubmitted,
    ];

    public static DateOnly Today(DateTimeOffset now) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, Eastern).DateTime);

    /// <summary>
    /// A rerun is a new scheduling, so it becomes the current cycle from its release date (UF3.5). Ties on release date
    /// break by scheduling ID so the choice is stable between requests.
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
