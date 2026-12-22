using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SettleCore.Domain.Ledger;
using SettleCore.Domain.Reconciliation;

namespace SettleCore.Infrastructure.Persistence.Configurations;

internal sealed class ReconciliationMatchConfiguration : IEntityTypeConfiguration<ReconciliationMatch>
{
    public void Configure(EntityTypeBuilder<ReconciliationMatch> builder)
    {
        builder.ToTable("reconciliation_matches");

        builder.HasKey(m => m.Id);

        builder.Property(m => m.StatementLineId)
            .IsRequired();

        builder.HasIndex(m => m.StatementLineId)
            .IsUnique();

        builder.HasOne<ExternalStatementLine>()
            .WithOne()
            .HasForeignKey<ReconciliationMatch>(m => m.StatementLineId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(m => m.JournalEntryId);

        builder.HasOne<JournalEntry>()
            .WithMany()
            .HasForeignKey(m => m.JournalEntryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(m => m.Strategy)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(m => m.MatchedAtUtc)
            .IsRequired();

        builder.Property(m => m.Notes)
            .HasMaxLength(500);

        builder.PrimitiveCollection(m => m.InvoiceIds)
            .HasColumnName("invoice_ids")
            .IsRequired();

        builder.ComplexProperty(m => m.ExpectedGrossTotal, money =>
        {
            money.Property(p => p.Amount)
                .HasColumnName("expected_gross_amount")
                .HasPrecision(18, 4)
                .IsRequired();

            money.Property(p => p.Currency)
                .HasColumnName("expected_gross_currency")
                .HasMaxLength(3)
                .IsRequired();
        });

        builder.ComplexProperty(m => m.ActualSettledAmount, money =>
        {
            money.Property(p => p.Amount)
                .HasColumnName("actual_settled_amount")
                .HasPrecision(18, 4)
                .IsRequired();

            money.Property(p => p.Currency)
                .HasColumnName("actual_settled_currency")
                .HasMaxLength(3)
                .IsRequired();
        });

        builder.ComplexProperty(m => m.VarianceAmount, money =>
        {
            money.Property(p => p.Amount)
                .HasColumnName("variance_amount")
                .HasPrecision(18, 4)
                .IsRequired();

            money.Property(p => p.Currency)
                .HasColumnName("variance_currency")
                .HasMaxLength(3)
                .IsRequired();
        });
    }
}
