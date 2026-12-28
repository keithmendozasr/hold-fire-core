using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoldFire.Api.Data.Configurations;

internal sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public const int ReasonMaxLength = 500;

    public void Configure(EntityTypeBuilder<AuditEntry> entry)
    {
        entry
            .Property(e => e.Action)
            .HasConversion<string>()
            .HasMaxLength(64);

        entry
            .Property(e => e.TargetKind)
            .HasConversion<string>()
            .HasMaxLength(32);

        entry
            .Property(e => e.Role)
            .HasConversion<string>()
            .HasMaxLength(32);

        entry
            .Property(e => e.Reason)
            .HasMaxLength(ReasonMaxLength);

        entry.HasIndex(e => new { e.At, e.Id });

        entry.ToTable(table => table.HasCheckConstraint(
            "ck_audit_entries_reading_has_reason",
            "action <> 'ReasoningRead' OR (reason IS NOT NULL AND length(btrim(reason)) > 0)"));
    }
}
