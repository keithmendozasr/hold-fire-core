using DotNet.Testcontainers.Containers;
using HoldFire.Api.Data;
using HoldFire.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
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

    /// <summary>Runs a script with psql in the container, the way an operator would against the real database.</summary>
    public static async Task<ExecResult> RunScriptAsync(
        string path,
        IReadOnlyDictionary<string, string> variables)
    {
        var running = container ?? throw new InvalidOperationException("The PostgreSQL container has not started.");
        var connection = new NpgsqlConnectionStringBuilder(ConnectionString);
        var target = $"/tmp/{Guid.NewGuid():N}.sql";

        await running.CopyAsync(await File.ReadAllBytesAsync(path), target);

        return await running.ExecAsync(
        [
            "psql",
            "--username", connection.Username!,
            "--dbname", connection.Database!,
            .. variables.SelectMany(variable => new[] { "--set", $"{variable.Key}={variable.Value}" }),
            "--file", target,
        ]);
    }

    /// <summary>A database of its own with no tables yet, for a test that applies the migrations itself.</summary>
    public static async Task<HoldFireDbContext> CreateEmptyAsync()
    {
        var name = $"empty_{Guid.NewGuid():N}";

        await using var connection = new NpgsqlConnection(ConnectionString);
        await using var command = new NpgsqlCommand($"CREATE DATABASE {name}", connection);

        await connection.OpenAsync();
        await command.ExecuteNonQueryAsync();

        return CreateContext(new NpgsqlConnectionStringBuilder(ConnectionString) { Database = name }.ConnectionString);
    }

    public static HoldFireDbContext CreateContext() => CreateContext(ConnectionString);

    private static HoldFireDbContext CreateContext(string connectionString)
    {
        var options = new DbContextOptionsBuilder<HoldFireDbContext>();

        options.UseHoldFireDatabase(connectionString);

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
