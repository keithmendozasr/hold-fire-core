using HoldFire.Api.Features.Attempts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoldFire.Api.Data.Configurations;

internal sealed class AttemptConfiguration : IEntityTypeConfiguration<Attempt>
{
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
            .OnDelete(DeleteBehavior.Cascade);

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
            .Property(a => a.Version)
            .IsRowVersion();

        attempt
            .HasIndex(a => new { a.AccountId, a.SchedulingId });

        attempt
            .HasIndex(a => new { a.State, a.LastActivityAt });
    }
}
