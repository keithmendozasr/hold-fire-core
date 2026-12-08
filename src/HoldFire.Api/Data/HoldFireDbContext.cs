using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Data;

public class HoldFireDbContext(DbContextOptions<HoldFireDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<Scenario> Scenarios => Set<Scenario>();

    public DbSet<ScenarioVersion> ScenarioVersions => Set<ScenarioVersion>();

    public DbSet<Scheduling> Schedulings => Set<Scheduling>();

    public DbSet<Attempt> Attempts => Set<Attempt>();

    public DbSet<ImageGrant> ImageGrants => Set<ImageGrant>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HoldFireDbContext).Assembly);
}
