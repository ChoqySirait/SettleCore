using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SettleCore.Domain.Reconciliation;

namespace SettleCore.Infrastructure.Persistence.Configurations;

internal sealed class InternalInvoiceConfiguration : IEntityTypeConfiguration<InternalInvoice>
{
    public void Configure(EntityTypeBuilder<InternalInvoice> builder)
    {
        builder.ToTable("internal_invoices");

        builder.HasKey(i => i.Id);

        builder.Property(i => i.InvoiceNumber)
            .HasMaxLength(64)
            .IsRequired();

        builder.HasIndex(i => i.InvoiceNumber)
            .IsUnique();

        builder.Property(i => i.Channel)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(i => i.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(i => i.IssuedAtUtc)
            .IsRequired();

        builder.Property(i => i.Description)
            .HasMaxLength(200);

        builder.Property(i => i.ResolutionReason)
            .HasMaxLength(500);

        builder.ComplexProperty(i => i.GrossAmount, money =>
        {
            money.Property(m => m.Amount)
                .HasColumnName("gross_amount")
                .HasPrecision(18, 4)
                .IsRequired();

            money.Property(m => m.Currency)
                .HasColumnName("gross_currency")
                .HasMaxLength(3)
                .IsRequired();
        });

        builder.ComplexProperty(i => i.SettledAmount, money =>
        {
            money.Property(m => m.Amount)
                .HasColumnName("settled_amount")
                .HasPrecision(18, 4)
                .IsRequired();

            money.Property(m => m.Currency)
                .HasColumnName("settled_currency")
                .HasMaxLength(3)
                .IsRequired();
        });

        builder.HasIndex(i => new { i.Channel, i.Status, i.IssuedAtUtc });

        builder.Ignore(i => i.RemainingAmount);
    }
}
