using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SettleCore.Domain.Reconciliation;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Infrastructure.Persistence.Configurations;

internal sealed class ExternalStatementLineConfiguration : IEntityTypeConfiguration<ExternalStatementLine>
{
    public void Configure(EntityTypeBuilder<ExternalStatementLine> builder)
    {
        builder.ToTable("external_statement_lines");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Channel)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(s => s.ExternalReference)
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(s => s.ValueDate)
            .IsRequired();

        builder.Property(s => s.Direction)
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();

        builder.Property(s => s.MatchStatus)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(s => s.DisputeReason)
            .HasMaxLength(500);

        builder.Property(s => s.Fingerprint)
            .HasConversion(
                fp => fp.Value,
                hash => StatementFingerprint.FromExisting(hash))
            .HasMaxLength(64)
            .IsRequired();

        builder.HasIndex(s => s.Fingerprint)
            .IsUnique();

        builder.ComplexProperty(s => s.Amount, money =>
        {
            money.Property(m => m.Amount)
                .HasColumnName("amount")
                .HasPrecision(18, 4)
                .IsRequired();

            money.Property(m => m.Currency)
                .HasColumnName("currency")
                .HasMaxLength(3)
                .IsRequired();
        });

        builder.HasIndex(s => new { s.Channel, s.MatchStatus, s.ValueDate });
    }
}
