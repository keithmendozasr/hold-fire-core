using Microsoft.EntityFrameworkCore;

namespace HoldFire.Api.Data;

public class HoldFireDbContext(DbContextOptions<HoldFireDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<Session> Sessions => Set<Session>();

    public DbSet<AccountLink> AccountLinks => Set<AccountLink>();

    public DbSet<Passkey> Passkeys => Set<Passkey>();

    public DbSet<PasskeyChallenge> PasskeyChallenges => Set<PasskeyChallenge>();

    public DbSet<Scenario> Scenarios => Set<Scenario>();

    public DbSet<ScenarioVersion> ScenarioVersions => Set<ScenarioVersion>();

    public DbSet<Scheduling> Schedulings => Set<Scheduling>();

    public DbSet<Attempt> Attempts => Set<Attempt>();

    public DbSet<ImageGrant> ImageGrants => Set<ImageGrant>();

    public DbSet<PromptVersion> PromptVersions => Set<PromptVersion>();

    public DbSet<BannedPhrase> BannedPhrases => Set<BannedPhrase>();

    public DbSet<GradingRun> GradingRuns => Set<GradingRun>();

    public DbSet<GraderCall> GraderCalls => Set<GraderCall>();

    public DbSet<DeletedUserAttempt> DeletedUserAttempts => Set<DeletedUserAttempt>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HoldFireDbContext).Assembly);
}
