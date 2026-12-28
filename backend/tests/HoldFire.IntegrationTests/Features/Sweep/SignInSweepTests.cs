using HoldFire.Api.Data;
using HoldFire.Api.Features.Sessions;
using HoldFire.Api.Features.SignIn;
using HoldFire.IntegrationTests.Infrastructure;
using HoldFire.Sweep;
using Microsoft.EntityFrameworkCore;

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
}
