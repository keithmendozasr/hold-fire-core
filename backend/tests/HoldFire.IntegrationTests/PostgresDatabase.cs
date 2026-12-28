using HoldFire.Api.Data;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace HoldFire.IntegrationTests;

/// <summary>
/// Lives in the root namespace so NUnit runs it once for every test in the assembly. Starts one real PostgreSQL 18 container for the whole test run (ADR 0001) and applies the migrations once,
/// the same way the migration step does before the API takes traffic.
/// </summary>
[SetUpFixture]
public sealed class PostgresDatabase
{
    private static PostgreSqlContainer? container;

    public static string ConnectionString => container?.GetConnectionString()
        ?? throw new InvalidOperationException("The PostgreSQL container has not started.");

    [OneTimeSetUp]
    public async Task StartAndMigrate()
    {
        container = new PostgreSqlBuilder("postgres:18").Build();

        await container.StartAsync();

        await using var context = CreateContext();

        await context.Database.MigrateAsync();
        await TestPrompts.StoreAsync(context);
    }

    [OneTimeTearDown]
    public async Task Stop()
    {
        if (container is not null)
        {
            await container.DisposeAsync();
        }
    }

    public static HoldFireDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<HoldFireDbContext>();

        options.UseHoldFireDatabase(ConnectionString);

        return new HoldFireDbContext(options.Options);
    }

    /// <summary>Returns once another connection waits for a lock that this one's transaction holds.</summary>
    public static async Task WaitUntilBlockingAsync(HoldFireDbContext database)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));

        while (!await database.Database
            .SqlQuery<bool>($"SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE pg_backend_pid() = ANY (pg_blocking_pids(pid))) AS \"Value\"")
            .SingleAsync(limit.Token))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), limit.Token);
        }
    }
}
