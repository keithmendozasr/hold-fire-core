using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoldFire.Api.Data.Configurations;

internal sealed class ScenarioConfiguration : IEntityTypeConfiguration<Scenario>
{
    public void Configure(EntityTypeBuilder<Scenario> scenario)
    {
        scenario
            .HasMany(s => s.Versions)
            .WithOne(v => v.Scenario)
            .HasForeignKey(v => v.ScenarioId)
            .OnDelete(DeleteBehavior.Restrict);

        scenario
            .HasMany(s => s.Schedulings)
            .WithOne(s => s.Scenario)
            .HasForeignKey(s => s.ScenarioId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
