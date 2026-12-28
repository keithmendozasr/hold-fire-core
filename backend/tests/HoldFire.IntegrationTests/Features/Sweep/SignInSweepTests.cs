using HoldFire.Api.Data;
using HoldFire.Api.Features.Attempts;
using HoldFire.Api.Features.Sessions;
using HoldFire.Api.Features.SignIn;
using HoldFire.IntegrationTests.Infrastructure;
using HoldFire.Sweep;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HoldFire.IntegrationTests.Features.Sweep;

/// <summary>Has a database of its own, since the sweep would delete the sessions other fixtures are using.</summary>
[TestFixture]
public class SignInSweepTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 15, 0, 0, TimeSpan.Zero);

    private HoldFireDbContext database = null!;

    private Account account = null!;

    [SetUp]
    public async Task CreateDatabase()
    {
        database = await PostgresDatabase.CreateEmptyAsync();
        await database.Database.MigrateAsync();

        account = new Account { Id = Guid.CreateVersion7(), Status = AccountStatus.Active, CreatedAt = Now };
        database.Add(account);
        await database.SaveChangesAsync();
    }

    [TearDown]
    public async Task DisposeDatabase() => await database.DisposeAsync();

    private Session NewSession(
        SessionMode? mode,
        TimeSpan age,
        TimeSpan idle,
        bool ended = false) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            AccountId = account.Id,
            Mode = mode,
            CreatedAt = Now - age,
            LastUsedAt = Now - idle,
            EndedAt = ended ? Now : null,
        };

    private AccountLink NewLink(
        TimeSpan age,
        TimeSpan lifetime,
        bool used = false) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            AccountId = account.Id,
            Purpose = LinkPurpose.SignIn,
            TokenHash = Guid.NewGuid().ToByteArray(),
            CreatedAt = Now - age,
            ExpiresAt = Now - age + lifetime,
            UsedAt = used ? Now - age : null,
        };

    [Test]
    public async Task SessionsThatEndedOrExpiredAreDeleted()
    {
        var minute = TimeSpan.FromMinutes(1);
        Session[] kept =
        [
            NewSession(SessionMode.Trainee, SessionRules.TraineeMaxLength - minute, SessionRules.TraineeIdleLimit - minute),
            NewSession(SessionMode.Admin, SessionRules.AdminMaxLength - minute, SessionRules.AdminIdleLimit - minute),
            NewSession(null, minute, minute),
        ];

        database.AddRange(kept.AsEnumerable());
        database.AddRange(
            NewSession(SessionMode.Trainee, minute, minute, ended: true),
            NewSession(SessionMode.Trainee, SessionRules.TraineeIdleLimit, SessionRules.TraineeIdleLimit),
            NewSession(SessionMode.Trainee, SessionRules.TraineeMaxLength, minute),
            NewSession(SessionMode.Admin, SessionRules.AdminIdleLimit, SessionRules.AdminIdleLimit),
            NewSession(SessionMode.Admin, SessionRules.AdminMaxLength, minute),
            NewSession(null, SessionRules.AdminIdleLimit, SessionRules.AdminIdleLimit));
        await database.SaveChangesAsync();

        await SignInSweep.RunAsync(database, Now, NullLogger.Instance, CancellationToken.None);

        var left = await database.Sessions
            .AsNoTracking()
            .Select(session => session.Id)
            .ToListAsync();

        Assert.That(left, Is.EquivalentTo(kept.Select(session => session.Id)));
    }

    private Attempt NewAttempt(
        Session session,
        AttemptState state)
    {
        var scenario = new Scenario { Id = Guid.CreateVersion7(), Title = "[Test] Expired session" };

        return new Attempt
        {
            Id = Guid.CreateVersion7(),
            AccountId = account.Id,
            SessionId = session.Id,
            Scheduling = new Scheduling { Id = Guid.CreateVersion7(), Scenario = scenario },
            ScenarioVersion = new ScenarioVersion { Id = Guid.CreateVersion7(), Scenario = scenario, DisplayTimeMs = 2500 },
            State = state,
            StartedAt = Now.AddMinutes(-1),
            LastActivityAt = Now.AddMinutes(-1),
        };
    }

    [Test]
    public async Task ASessionThatExpiredUnnoticedAbandonsItsAttempt()
    {
        var session = NewSession(SessionMode.Trainee, SessionRules.TraineeMaxLength, TimeSpan.FromMinutes(1));
        var attempt = NewAttempt(session, AttemptState.Reading);

        database.AddRange(session, attempt);
        await database.SaveChangesAsync();
        database.ChangeTracker.Clear();

        await SignInSweep.RunAsync(database, Now, NullLogger.Instance, CancellationToken.None);

        var stored = await database.Attempts.SingleAsync(a => a.Id == attempt.Id);

        Assert.That((stored.State, stored.EndedAt), Is.EqualTo((AttemptState.Abandoned, (DateTimeOffset?)Now)));
    }

    [Test]
    public async Task ASessionThatCannotBeEndedDoesNotStopTheRest()
    {
        var unendable = NewSession(SessionMode.Trainee, SessionRules.TraineeMaxLength, TimeSpan.FromMinutes(1));
        var expired = NewSession(SessionMode.Trainee, SessionRules.TraineeMaxLength, TimeSpan.FromMinutes(1));

        // Without the time the image was served, no deadline can be worked out.
        database.AddRange(unendable, expired, NewAttempt(unendable, AttemptState.ImageServed));
        await database.SaveChangesAsync();
        database.ChangeTracker.Clear();

        var result = await SignInSweep.RunAsync(database, Now, NullLogger.Instance, CancellationToken.None);

        var left = await database.Sessions
            .Select(session => session.Id)
            .ToListAsync();

        Assert.That(result.Failed, Is.EqualTo(1));
        Assert.That(left, Is.EqualTo(new[] { unendable.Id }));
    }

    [Test]
    public async Task SpentLinksAreDeletedOnceTheHourlyLimitNoLongerCountsThem()
    {
        var hour = TimeSpan.FromHours(1);
        var tenMinutes = TimeSpan.FromMinutes(10);
        AccountLink[] kept =
        [
            NewLink(hour * 2, hour * 48),
            NewLink(tenMinutes * 2, tenMinutes),
            NewLink(tenMinutes, hour, used: true),
        ];

        database.AddRange(kept.AsEnumerable());
        database.AddRange(
            NewLink(hour, tenMinutes),
            NewLink(hour * 2, hour * 48, used: true));
        await database.SaveChangesAsync();

        await SignInSweep.RunAsync(database, Now, NullLogger.Instance, CancellationToken.None);

        var left = await database.AccountLinks
            .AsNoTracking()
            .Select(link => link.Id)
            .ToListAsync();

        Assert.That(left, Is.EquivalentTo(kept.Select(link => link.Id)));
    }

    [Test]
    public async Task ExpiredPasskeyChallengesAreDeleted()
    {
        var waiting = new PasskeyChallenge { Id = Guid.CreateVersion7(), State = "{}", ExpiresAt = Now.AddMinutes(1) };

        database.AddRange(waiting, new PasskeyChallenge { Id = Guid.CreateVersion7(), State = "{}", ExpiresAt = Now });
        await database.SaveChangesAsync();

        await SignInSweep.RunAsync(database, Now, NullLogger.Instance, CancellationToken.None);

        var left = await database.PasskeyChallenges
            .AsNoTracking()
            .Select(challenge => challenge.Id)
            .ToListAsync();

        Assert.That(left, Is.EqualTo(new[] { waiting.Id }));
    }
}
