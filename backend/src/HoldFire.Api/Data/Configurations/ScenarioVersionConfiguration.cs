using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoldFire.Api.Data.Configurations;

internal sealed class ScenarioVersionConfiguration : IEntityTypeConfiguration<ScenarioVersion>
{
    public void Configure(EntityTypeBuilder<ScenarioVersion> version)
    {
        version
            .HasIndex(v => new { v.ScenarioId, v.Number })
            .IsUnique();

        version
            .Property(v => v.ImageKey)
            .HasMaxLength(200);

        version
            .Property(v => v.CorrectDecision)
            .HasConversion<string>()
            .HasMaxLength(32);

        version.ToTable(table => table.HasCheckConstraint("ck_scenario_version_display_time_ms_positive", "display_time_ms > 0"));
    }
}
