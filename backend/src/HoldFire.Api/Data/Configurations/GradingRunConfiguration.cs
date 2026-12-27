using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoldFire.Api.Data.Configurations;

internal sealed class GradingRunConfiguration : IEntityTypeConfiguration<GradingRun>
{
    public void Configure(EntityTypeBuilder<GradingRun> run)
    {
        run
            .HasOne<Attempt>()
            .WithMany()
            .HasForeignKey(r => r.AttemptId)
            .OnDelete(DeleteBehavior.Cascade);

        run
            .HasMany(r => r.Calls)
            .WithOne()
            .HasForeignKey(c => c.GradingRunId)
            .OnDelete(DeleteBehavior.Cascade);

        run
            .Property(r => r.Trigger)
            .HasConversion<string>()
            .HasMaxLength(32);

        run
            .Property(r => r.Result)
            .HasConversion<string>()
            .HasMaxLength(32);
    }
}
