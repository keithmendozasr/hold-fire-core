using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using HoldFire.IntegrationTests.Infrastructure;
using HoldFire.Sweep;
using Microsoft.EntityFrameworkCore;

namespace HoldFire.IntegrationTests.Features.Sweep;

/// <summary>
/// The sweep ends attempts nobody will come back to, using the attempt rules (checked in the unit tests) on what is
/// stored. It sweeps the whole shared database, so this fixture's dates are in 2033, after every other fixture's.
/// </summary>
[TestFixture]
public class AttemptSweepTests
{
    private const int DisplayTimeMs = 3000;

    private static readonly DateTimeOffset Now = new(2033, 3, 1, 15, 0, 0, TimeSpan.Zero);

    private Scheduling scheduling = null!;

    private Guid accountId;

    [OneTimeSetUp]
    public async Task CreateScenarioAndAccount()
    {
        scheduling = await TestScenarios.CreateAsync(new DateOnly(2033, 2, 1), DisplayTimeMs);

        await using var database = PostgresDatabase.CreateContext();

        accountId = database.Accounts.Add(new Account { Id = Guid.CreateVersion7(), Status = AccountStatus.Active, CreatedAt = Now }).Entity.Id;
        await database.SaveChangesAsync();
    }

    /// <summary>Stores a running attempt last active at <paramref name="lastActivityAt"/>; with an image, it hid then.</summary>
    private async Task<Guid> StoreAsync(
        AttemptState state,
        DateTimeOffset lastActivityAt)
    {
        await using var database = PostgresDatabase.CreateContext();

        var shown = state is AttemptState.ImageShown or AttemptState.Reasoning or AttemptState.AwaitingReason;
        var attempt = database.Attempts.Add(new Attempt
        {
            Id = Guid.CreateVersion7(),
            AccountId = accountId,
            SchedulingId = scheduling.Id,
            ScenarioVersionId = scheduling.Scenario.Versions[0].Id,
            Kind = AttemptKind.Scheduled,
            State = state,
            DisplayTimeMs = DisplayTimeMs,
            StartedAt = lastActivityAt.AddMinutes(-1),
            ReadyAt = state == AttemptState.Reading ? null : lastActivityAt.AddSeconds(-30),
            ImageShownAt = shown ? lastActivityAt.AddMilliseconds(-DisplayTimeMs) : null,
            ImageHiddenAt = shown ? lastActivityAt : null,
            Decision = state == AttemptState.Reasoning ? Decision.Shoot : null,
            CallAt = state == AttemptState.Reasoning ? lastActivityAt : null,
            LastActivityAt = lastActivityAt,
        }).Entity;

        await database.SaveChangesAsync();

        return attempt.Id;
    }

    private static async Task<SweepResult> SweepAsync()
    {
        await using var database = PostgresDatabase.CreateContext();

        return await AttemptSweep.RunAsync(database, Now, CancellationToken.None);
    }

    private static async Task<Attempt> StoredAsync(Guid attemptId)
    {
        await using var database = PostgresDatabase.CreateContext();

        return await database.Attempts.SingleAsync(a => a.Id == attemptId);
    }
}
