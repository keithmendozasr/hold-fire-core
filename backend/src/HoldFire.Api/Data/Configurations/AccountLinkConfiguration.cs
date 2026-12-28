using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoldFire.Api.Data.Configurations;

internal sealed class AccountLinkConfiguration : IEntityTypeConfiguration<AccountLink>
{
    public void Configure(EntityTypeBuilder<AccountLink> link)
    {
        link
            .HasOne<Account>()
            .WithMany()
            .HasForeignKey(l => l.AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        link
            .Property(l => l.Purpose)
            .HasConversion<string>()
            .HasMaxLength(32);

        link
            .Property(l => l.TokenHash)
            .HasMaxLength(32);

        link
            .HasIndex(l => l.TokenHash)
            .IsUnique();
    }
}
