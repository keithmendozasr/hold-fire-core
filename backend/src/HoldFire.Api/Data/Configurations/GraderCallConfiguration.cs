using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoldFire.Api.Data.Configurations;

internal sealed class GraderCallConfiguration : IEntityTypeConfiguration<GraderCall>
{
    public void Configure(EntityTypeBuilder<GraderCall> call)
    {
        call
            .HasOne<PromptVersion>()
            .WithMany()
            .HasForeignKey(c => c.PromptVersionId)
            .OnDelete(DeleteBehavior.Restrict);

        call
            .Property(c => c.ModelId)
            .HasMaxLength(AttemptConfiguration.ModelIdMaxLength);

        call
            .Property(c => c.Outcome)
            .HasConversion<string>()
            .HasMaxLength(32);
    }
}
