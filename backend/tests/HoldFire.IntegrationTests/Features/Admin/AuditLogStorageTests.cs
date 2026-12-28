using HoldFire.Api.Features.Audit;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HoldFire.IntegrationTests.Features.Admin;

/// <summary>PRD 0002 T5: the database itself keeps audit entries as they were written (ADR 0007).</summary>
[TestFixture]
public class AuditLogStorageTests
{
    [TestCase("UPDATE audit_entries SET action = 'AccountEnabled'")]
    [TestCase("DELETE FROM audit_entries")]
    [TestCase("TRUNCATE audit_entries")]
    public async Task TheDatabaseRefusesToChangeAnEntry(string sql)
    {
        await using var database = PostgresDatabase.CreateContext();

        AuditLog.Record(database, Guid.NewGuid(), AuditAction.AccountDisabled, Guid.NewGuid(), DateTimeOffset.UtcNow);
        await database.SaveChangesAsync();

        Assert.That(
            () => database.Database.ExecuteSqlRawAsync(sql),
            Throws.TypeOf<PostgresException>().With.Message.Contains("cannot be changed or deleted"));
    }
}
