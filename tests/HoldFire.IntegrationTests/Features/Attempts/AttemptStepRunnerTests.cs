using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.IntegrationTests.Features.Attempts;

/// <summary>PRD 0004 T2: a step that keeps racing another request is refused, not left to fail the request.</summary>
[TestFixture]
public class AttemptStepRunnerTests
{
    private static readonly DateTimeOffset Started = new(2026, 12, 7, 15, 0, 0, TimeSpan.Zero);

    private Scheduling scheduling = null!;

    [OneTimeSetUp]
    public async Task StoreScenario() => scheduling = await TestScenarios.CreateAsync(new DateOnly(2026, 11, 30));

    [Test]
    public async Task AStepThatKeepsRacingAnotherRequestIsRefusedAsAConcurrentUpdate()
    {
        var attemptId = await StoreReadingAttemptAsync();

        await using var database = PostgresDatabase.CreateContext();

        var result = await AttemptStepRunner.RunAsync(
            database,
            database.Attempts.Where(attempt => attempt.Id == attemptId),
            attempt =>
            {
                TouchFromAnotherRequest(attemptId);
                attempt.LastActivityAt = Started.AddSeconds(1);

                return null;
            },
            CancellationToken.None);

        Assert.That(result.Refusal, Is.EqualTo(AttemptRefusal.ConcurrentUpdate));
        Assert.That(result.Attempt, Is.Not.Null);
    }

    private static void TouchFromAnotherRequest(Guid attemptId)
    {
        using var other = PostgresDatabase.CreateContext();

        other.Attempts
            .Where(attempt => attempt.Id == attemptId)
            .ExecuteUpdate(update => update.SetProperty(attempt => attempt.LastActivityAt, Started.AddSeconds(2)));
    }

    private async Task<Guid> StoreReadingAttemptAsync()
    {
        await using var database = PostgresDatabase.CreateContext();

        var account = new Account { Id = Guid.CreateVersion7(), Status = AccountStatus.Active, CreatedAt = Started };
        var attempt = new Attempt
        {
            Id = Guid.CreateVersion7(),
            AccountId = account.Id,
            SchedulingId = scheduling.Id,
            ScenarioVersionId = await database.ScenarioVersions
                .Where(version => version.ScenarioId == scheduling.ScenarioId)
                .Select(version => version.Id)
                .SingleAsync(),
            Kind = AttemptKind.Scheduled,
            State = AttemptState.Reading,
            DisplayTimeMs = 2500,
            StartedAt = Started,
            LastActivityAt = Started,
        };

        database.Accounts.Add(account);
        database.Attempts.Add(attempt);
        await database.SaveChangesAsync();

        return attempt.Id;
    }
}
