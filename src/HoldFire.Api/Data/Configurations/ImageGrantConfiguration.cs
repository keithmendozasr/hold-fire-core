using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoldFire.Api.Data.Configurations;

internal sealed class ImageGrantConfiguration : IEntityTypeConfiguration<ImageGrant>
{
    public void Configure(EntityTypeBuilder<ImageGrant> grant)
    {
        grant.HasKey(g => g.AttemptId);

        grant
            .HasOne<Attempt>()
            .WithOne()
            .HasForeignKey<ImageGrant>(g => g.AttemptId)
            .OnDelete(DeleteBehavior.Cascade);

        grant
            .Property(g => g.TokenHash)
            .HasMaxLength(32);
    }
}
