using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoldFire.Api.Data.Configurations;

internal sealed class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> session)
    {
        session
            .HasOne(s => s.Account)
            .WithMany()
            .HasForeignKey(s => s.AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        session
            .Property(s => s.Method)
            .HasConversion<string>()
            .HasMaxLength(32);

        session
            .Property(s => s.Mode)
            .HasConversion<string>()
            .HasMaxLength(32);
    }
}
