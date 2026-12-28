using HoldFire.Api.Data;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace HoldFire.IntegrationTests.Features.Sessions;

/// <summary>The API refuses a cookie whose session is gone, so removing the rows is what ends the dev-only sessions (PRD 0002 13.7).</summary>
[TestFixture]
public class DevSessionRemovalTests
{
    [Test]
    public async Task TheMigrationRemovesTheSessionsAndKeepsTheAccounts()
    {
        await using var database = await PostgresDatabase.CreateEmptyAsync();

        var migrator = database.GetService<IMigrator>();
        var now = new DateTimeOffset(2026, 12, 20, 15, 0, 0, TimeSpan.Zero);
        var account = new Account { Id = Guid.CreateVersion7(), Status = AccountStatus.Active, CreatedAt = now };

        await migrator.MigrateAsync("AddAccountDeletion");
        database.Add(account);
        database.Add(new Session { Id = Guid.CreateVersion7(), AccountId = account.Id, CreatedAt = now, LastUsedAt = now });
        await database.SaveChangesAsync();

        await migrator.MigrateAsync();

        Assert.That(await database.Sessions.AsNoTracking().AnyAsync(), Is.False);
        Assert.That(await database.Accounts.AsNoTracking().AnyAsync(stored => stored.Id == account.Id));
    }
}
