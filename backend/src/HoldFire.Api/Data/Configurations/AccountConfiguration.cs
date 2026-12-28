using HoldFire.Api.Features.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoldFire.Api.Data.Configurations;

internal sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    /// <summary>Holds when two admins create the same account together, which a read before the insert cannot stop.</summary>
    public const string EmailIndex = "ux_accounts_email";

    public const int NameMaxLength = 100;

    public void Configure(EntityTypeBuilder<Account> account)
    {
        account
            .Property(a => a.Email)
            .HasMaxLength(EmailAddresses.MaxLength);

        account
            .HasIndex(a => a.Email)
            .HasDatabaseName(EmailIndex)
            .IsUnique();

        account
            .Property(a => a.Name)
            .HasMaxLength(NameMaxLength);

        account
            .Property(a => a.Role)
            .HasConversion<string>()
            .HasMaxLength(32);

        account
            .Property(a => a.Status)
            .HasConversion<string>()
            .HasMaxLength(32);

        account.ToTable(table =>
        {
            table.HasCheckConstraint("ck_accounts_email_lower_case", "email = lower(email)");
            table.HasCheckConstraint(
                "ck_accounts_admin_email",
                $"role = 'Trainee' OR (email IS NOT NULL AND email LIKE '%{EmailAddresses.AdminDomain}')");
        });
    }
}
