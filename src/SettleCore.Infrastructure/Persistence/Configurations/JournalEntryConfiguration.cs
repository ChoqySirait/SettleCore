using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SettleCore.Domain.Ledger;

namespace SettleCore.Infrastructure.Persistence.Configurations;

internal sealed class JournalEntryConfiguration : IEntityTypeConfiguration<JournalEntry>
{
    public void Configure(EntityTypeBuilder<JournalEntry> builder)
    {
        builder.ToTable("journal_entries");

        builder.HasKey(j => j.Id);

        builder.Property(j => j.ReferenceCode)
            .HasMaxLength(64)
            .IsRequired();

        builder.HasIndex(j => j.ReferenceCode)
            .IsUnique();

        builder.Property(j => j.Description)
            .HasMaxLength(500)
            .IsRequired();

        builder.Property(j => j.PostedAtUtc)
            .IsRequired();

        builder.Property(j => j.ReversesEntryId);

        builder.HasOne<JournalEntry>()
            .WithMany()
            .HasForeignKey(j => j.ReversesEntryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(j => j.Lines)
            .WithOne()
            .HasForeignKey("JournalEntryId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict);

        builder.Metadata
            .FindNavigation(nameof(JournalEntry.Lines))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(j => j.TotalDebits);
        builder.Ignore(j => j.TotalCredits);
        builder.Ignore(j => j.IsReversal);
    }
}
