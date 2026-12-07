using HoldFire.Api.Data;

namespace HoldFire.IntegrationTests.Infrastructure;

/// <summary>Stores scenarios for a test straight in the database, as the hand-loaded seed does.</summary>
public static class TestScenarios
{
    /// <summary>A published scenario with one version, scheduled for the given date; returns the scheduling.</summary>
    public static async Task<Scheduling> CreateAsync(
        DateOnly releaseDate,
        int displayTimeMs = 2500)
    {
        await using var database = PostgresDatabase.CreateContext();

        var scenario = new Scenario { Id = Guid.CreateVersion7(), Published = true };
        var scheduling = new Scheduling { Id = Guid.CreateVersion7(), Scenario = scenario, ReleaseDate = releaseDate };

        scenario.Versions.Add(new ScenarioVersion
        {
            Id = Guid.CreateVersion7(),
            Number = 1,
            ContextText = "[Test] A person steps out between two parked vans.",
            ImageKey = $"test-{Guid.NewGuid()}",
            DisplayTimeMs = displayTimeMs,
            CreatedAt = DateTimeOffset.UtcNow,
        });
        database.Schedulings.Add(scheduling);
        await database.SaveChangesAsync();

        return scheduling;
    }
}
