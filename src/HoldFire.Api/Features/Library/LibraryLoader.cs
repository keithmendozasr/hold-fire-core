using HoldFire.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Features.Library;

/// <summary>Reads what <see cref="LibraryRules"/> needs for one trainee and builds their library.</summary>
public static class LibraryLoader
{
    public static async Task<TraineeLibrary> LoadAsync(
        HoldFireDbContext database,
        Guid accountId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var published = await database.Schedulings
            .Where(scheduling => scheduling.Scenario.Published)
            .Select(scheduling => new ScheduledRelease(
                scheduling.Id,
                scheduling.ScenarioId,
                scheduling.Scenario.Title,
                scheduling.ReleaseDate))
            .ToListAsync(cancellationToken);
        var done = await database.Attempts
            .Where(attempt => attempt.AccountId == accountId && LibraryRules.DoneStates.Contains(attempt.State))
            .Select(attempt => attempt.SchedulingId)
            .Distinct()
            .ToListAsync(cancellationToken);

        return LibraryRules.Build(published, done.ToHashSet(), LibraryRules.Today(now));
    }
}
