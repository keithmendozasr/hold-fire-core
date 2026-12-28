using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoldFire.Api.Data.Configurations;

internal sealed class DeletedUserAttemptConfiguration : IEntityTypeConfiguration<DeletedUserAttempt>
{
    public void Configure(EntityTypeBuilder<DeletedUserAttempt> attempt)
    {
        attempt
            .HasOne<ScenarioVersion>()
            .WithMany()
            .HasForeignKey(a => a.ScenarioVersionId)
            .OnDelete(DeleteBehavior.Restrict);

        attempt
            .HasOne<Scheduling>()
            .WithMany()
            .HasForeignKey(a => a.SchedulingId)
            .OnDelete(DeleteBehavior.Restrict);

        attempt
            .HasOne<PromptVersion>()
            .WithMany()
            .HasForeignKey(a => a.PromptVersionId)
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
            .Property(a => a.GradingStatus)
            .HasConversion<string>()
            .HasMaxLength(32);

        attempt
            .Property(a => a.GraderModelId)
            .HasMaxLength(AttemptConfiguration.ModelIdMaxLength);
    }
}
