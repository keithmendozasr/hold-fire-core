using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HoldFire.Api.Data.Configurations;

internal sealed class BannedPhraseConfiguration : IEntityTypeConfiguration<BannedPhrase>
{
    public void Configure(EntityTypeBuilder<BannedPhrase> phrase)
    {
        phrase
            .Property(p => p.Phrase)
            .HasMaxLength(200);

        phrase
            .HasIndex(p => p.Phrase)
            .IsUnique();

        phrase.ToTable(table => table.HasCheckConstraint("ck_banned_phrases_phrase_not_blank", "length(btrim(phrase)) > 0"));
    }
}
