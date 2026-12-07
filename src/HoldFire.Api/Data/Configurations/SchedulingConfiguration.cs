using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoldFire.Api.Data.Configurations;

internal sealed class SchedulingConfiguration : IEntityTypeConfiguration<Scheduling>
{
    public void Configure(EntityTypeBuilder<Scheduling> scheduling) => scheduling.HasIndex(s => s.ReleaseDate);
}
