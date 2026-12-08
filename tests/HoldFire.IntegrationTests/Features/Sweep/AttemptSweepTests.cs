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

    [Test]
    public async Task StaleAttemptsAreAbandonedOrRecordedAsADistraction()
    {
        var inactiveFor5Minutes = Now - AttemptRules.InactivityLimit;
        var reading = await StoreAsync(AttemptState.Reading, inactiveFor5Minutes);
        var imageIssued = await StoreAsync(AttemptState.ImageIssued, inactiveFor5Minutes);
        var reasoning = await StoreAsync(AttemptState.Reasoning, inactiveFor5Minutes);
        var imageShown = await StoreAsync(AttemptState.ImageShown, Now.AddMinutes(-10));
        var awaitingReason = await StoreAsync(AttemptState.AwaitingReason, Now.AddMinutes(-10));

        await SweepAsync();

        foreach (var abandoned in new[] { reading, imageIssued, reasoning })
        {
            var stored = await StoredAsync(abandoned);

            Assert.That(stored.State, Is.EqualTo(AttemptState.Abandoned));
            Assert.That(stored.EndedAt, Is.EqualTo(Now));
        }

        foreach (var noDecision in new[] { imageShown, awaitingReason })
        {
            var stored = await StoredAsync(noDecision);

            Assert.That(stored.State, Is.EqualTo(AttemptState.NoDecisionSubmitted));
            Assert.That(stored.NoDecisionReason, Is.EqualTo(NoDecisionReason.Distraction));
            Assert.That(stored.NoDecisionRecordedBySystem, Is.True);
        }
    }

    [Test]
    public async Task RecentAttemptsAreLeftAlone()
    {
        var inactiveFor4Minutes59 = Now - AttemptRules.InactivityLimit + TimeSpan.FromSeconds(1);
        var recent = new Dictionary<Guid, AttemptState>
        {
            [await StoreAsync(AttemptState.Reading, inactiveFor4Minutes59)] = AttemptState.Reading,
            [await StoreAsync(AttemptState.ImageIssued, inactiveFor4Minutes59)] = AttemptState.ImageIssued,
            [await StoreAsync(AttemptState.Reasoning, inactiveFor4Minutes59)] = AttemptState.Reasoning,
            [await StoreAsync(AttemptState.ImageShown, Now.AddSeconds(-3))] = AttemptState.ImageShown,
            [await StoreAsync(AttemptState.AwaitingReason, Now.AddMinutes(-1))] = AttemptState.AwaitingReason,
        };

        await SweepAsync();

        foreach (var (attemptId, state) in recent)
        {
            Assert.That((await StoredAsync(attemptId)).State, Is.EqualTo(state));
        }
    }

    [Test]
    public async Task AWindowThatClosedWithNoCallMovesToThePicker()
    {
        var attemptId = await StoreAsync(AttemptState.ImageShown, Now.AddSeconds(-7));

        await SweepAsync();

        Assert.That((await StoredAsync(attemptId)).State, Is.EqualTo(AttemptState.AwaitingReason));
    }

    [Test]
    public async Task ASecondSweepChangesNothing()
    {
        await StoreAsync(AttemptState.Reasoning, Now.AddMinutes(-30));
        await SweepAsync();

        var second = await SweepAsync();

        Assert.That(second, Is.EqualTo(new SweepResult(0, 0)));
    }
}
