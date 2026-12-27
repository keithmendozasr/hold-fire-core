using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;

namespace HoldFire.IntegrationTests.Infrastructure;

/// <summary>
/// Stores scenarios and attempts for a test straight in the database, as the hand-loaded seed does. Every fixture
/// shares one database, and the library reads all of it, so each fixture keeps its release dates in its own year and
/// sets its clock there: a fixture sees earlier years' scenarios as old releases and never sees later years'.
/// </summary>
public static class TestScenarios
{
    public static async Task<Scheduling> CreateAsync(
        DateOnly releaseDate,
        int displayTimeMs = 2500,
        bool published = true,
        bool withVersion = true,
        Decision correctDecision = Decision.NoShoot)
    {
        await using var database = PostgresDatabase.CreateContext();

        var scenario = new Scenario { Id = Guid.CreateVersion7(), Title = $"[Test] {releaseDate:O}", Published = published };
        var scheduling = new Scheduling { Id = Guid.CreateVersion7(), Scenario = scenario, ReleaseDate = releaseDate };

        if (withVersion)
        {
            scenario.Versions.Add(new ScenarioVersion
            {
                Id = Guid.CreateVersion7(),
                Number = 1,
                ContextText = "[Test] A person steps out between two parked vans.",
                ImageKey = $"test-{Guid.NewGuid()}",
                DisplayTimeMs = displayTimeMs,
                ImageDescription = "[Test] He holds a phone at his side.",
                CorrectDecision = correctDecision,
                ExpectedAnswer = "[Test] The hands are empty but for a phone.",
                SampleAnswer0 = "[Test] Sample 0.",
                SampleAnswer3 = "[Test] Sample 3.",
                SampleAnswer5 = "[Test] Sample 5.",
                CreatedAt = DateTimeOffset.UtcNow,
            });
        }

        database.Schedulings.Add(scheduling);
        await database.SaveChangesAsync();

        return scheduling;
    }

    public static async Task AddAttemptAsync(
        Guid accountId,
        Scheduling scheduling,
        AttemptState state)
    {
        await using var database = PostgresDatabase.CreateContext();

        var now = DateTimeOffset.UtcNow;

        database.Attempts.Add(new Attempt
        {
            Id = Guid.CreateVersion7(),
            AccountId = accountId,
            SchedulingId = scheduling.Id,
            ScenarioVersionId = scheduling.Scenario.Versions[0].Id,
            Kind = AttemptKind.Scheduled,
            State = state,
            DisplayTimeMs = scheduling.Scenario.Versions[0].DisplayTimeMs,
            StartedAt = now,
            LastActivityAt = now,
            EndedAt = AttemptRules.IsTerminal(state) ? now : null,
        });
        await database.SaveChangesAsync();
    }
}
