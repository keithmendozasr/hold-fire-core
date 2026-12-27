using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoldFire.Api.Data.Configurations;

internal sealed class PromptVersionConfiguration : IEntityTypeConfiguration<PromptVersion>
{
    public void Configure(EntityTypeBuilder<PromptVersion> version)
    {
        version
            .HasIndex(v => v.Number)
            .IsUnique();

        version
            .HasIndex(v => v.Active)
            .HasDatabaseName("ux_prompt_versions_active")
            .IsUnique()
            .HasFilter("active");
    }
}
