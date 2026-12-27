using HoldFire.Api.Features.Attempts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoldFire.Api.Data.Configurations;

internal sealed class AttemptConfiguration : IEntityTypeConfiguration<Attempt>
{
    /// <summary>
    /// Holds when two requests start an attempt at the same scheduling together, which a read before the insert
    /// cannot stop. The filter lists the terminal states of <see cref="AttemptRules.TerminalStates"/> by name.
    /// </summary>
    public const string RunningAttemptIndex = "ux_attempts_running_per_scheduling";

    public const int ModelIdMaxLength = 100;

    public void Configure(EntityTypeBuilder<Attempt> attempt)
    {
        attempt
            .HasOne<Account>()
            .WithMany()
            .HasForeignKey(a => a.AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        attempt
            .HasOne<Session>()
            .WithMany()
            .HasForeignKey(a => a.SessionId)
            .OnDelete(DeleteBehavior.SetNull);

        attempt
            .HasOne(a => a.Scheduling)
            .WithMany()
            .HasForeignKey(a => a.SchedulingId)
            .OnDelete(DeleteBehavior.Restrict);

        attempt
            .HasOne(a => a.ScenarioVersion)
            .WithMany()
            .HasForeignKey(a => a.ScenarioVersionId)
            .OnDelete(DeleteBehavior.Restrict);

        attempt
            .Property(a => a.Kind)
            .HasConversion<string>()
            .HasMaxLength(32);

        attempt
            .Property(a => a.State)
            .HasConversion<string>()
            .HasMaxLength(32);

        attempt
            .Property(a => a.Decision)
            .HasConversion<string>()
            .HasMaxLength(32);

        attempt
            .Property(a => a.NoDecisionReason)
            .HasConversion<string>()
            .HasMaxLength(32);

        attempt
            .Property(a => a.Reasoning)
            .HasMaxLength(AttemptTextLimits.ReasoningMaxLength);

        attempt
            .Property(a => a.NoDecisionOtherText)
            .HasMaxLength(AttemptTextLimits.OtherTextMaxLength);

        attempt
            .HasOne<PromptVersion>()
            .WithMany()
            .HasForeignKey(a => a.PromptVersionId)
            .OnDelete(DeleteBehavior.Restrict);

        attempt
            .Property(a => a.GradingStatus)
            .HasConversion<string>()
            .HasMaxLength(32);

        attempt
            .Property(a => a.GradingTrigger)
            .HasConversion<string>()
            .HasMaxLength(32);

        attempt
            .Property(a => a.GraderModelId)
            .HasMaxLength(ModelIdMaxLength);

        attempt
            .Property(a => a.Version)
            .IsRowVersion();

        attempt
            .HasIndex(a => new { a.AccountId, a.SchedulingId }, "AccountScheduling");

        attempt
            .HasIndex(a => new { a.State, a.LastActivityAt });

        attempt
            .HasIndex(a => a.GradingStartedAt)
            .HasFilter("grading_status = 'Pending'");

        attempt
            .HasIndex(a => new { a.AccountId, a.SchedulingId }, "AccountSchedulingRunning")
            .HasDatabaseName(RunningAttemptIndex)
            .IsUnique()
            .HasFilter("state NOT IN ('Submitted', 'NoDecisionSubmitted', 'Abandoned')");
    }
}
