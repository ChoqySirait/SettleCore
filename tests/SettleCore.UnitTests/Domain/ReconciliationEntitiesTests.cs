using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Common.Exceptions;
using SettleCore.Domain.Reconciliation;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.UnitTests.Domain;

public class ReconciliationEntitiesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void InternalInvoice_Should_Support_Partial_Payments_And_Reject_OverSettlement()
    {
        InternalInvoice invoice = InternalInvoice.Create(
            "INV-2026-001",
            PaymentChannel.VirtualAccount,
            Money.Of(200_000m, "IDR"),
            Now);

        Assert.Equal(InvoiceStatus.Unmatched, invoice.Status);
        Assert.Equal(Money.Of(200_000m, "IDR"), invoice.RemainingAmount);

        invoice.ApplySettlement(Money.Of(80_000m, "IDR"));
        Assert.Equal(InvoiceStatus.PartiallySettled, invoice.Status);
        Assert.Equal(Money.Of(120_000m, "IDR"), invoice.RemainingAmount);

        Assert.Throws<InvalidDomainStateException>(() =>
            invoice.ApplySettlement(Money.Of(120_001m, "IDR")));

        invoice.ApplySettlement(Money.Of(120_000m, "IDR"));
        Assert.Equal(InvoiceStatus.Matched, invoice.Status);
        Assert.True(invoice.RemainingAmount.IsZero);

        Assert.Throws<InvalidDomainStateException>(() =>
            invoice.ApplySettlement(Money.Of(1m, "IDR")));
    }

    [Fact]
    public void InternalInvoice_Should_Support_Variance_Match_And_Audit_WriteOff()
    {
        InternalInvoice mdrInvoice = InternalInvoice.Create(
            "INV-2026-002",
            PaymentChannel.Qris,
            Money.Of(100_000m, "IDR"),
            Now);

        mdrInvoice.MarkMatchedWithVariance(Money.Of(99_300m, "IDR"), "QRIS 0.7% MDR deducted");
        Assert.Equal(InvoiceStatus.MatchedWithVariance, mdrInvoice.Status);
        Assert.Equal(Money.Of(99_300m, "IDR"), mdrInvoice.SettledAmount);

        InternalInvoice writeOffInvoice = InternalInvoice.Create(
            "INV-2026-003",
            PaymentChannel.Cash,
            Money.Of(50_000m, "IDR"),
            Now);

        Assert.Throws<InvalidDomainStateException>(() => writeOffInvoice.WriteOff("  "));
        writeOffInvoice.WriteOff("Confirmed bank chargeback");
        Assert.Equal(InvoiceStatus.WrittenOff, writeOffInvoice.Status);
    }

    [Fact]
    public void ExternalStatementLine_Should_Generate_Fingerprint_And_Prevent_Double_Match()
    {
        ExternalStatementLine line = ExternalStatementLine.Create(
            PaymentChannel.Qris,
            "QRIS-BATCH-01",
            new DateOnly(2026, 12, 19),
            Money.Of(496_500m, "IDR"),
            StatementDirection.Inflow);

        Assert.Equal(64, line.Fingerprint.Value.Length);
        Assert.Equal(StatementMatchStatus.Unmatched, line.MatchStatus);

        line.MarkMatched();
        Assert.Equal(StatementMatchStatus.Matched, line.MatchStatus);

        Assert.Throws<InvalidDomainStateException>(() => line.MarkMatched());
        Assert.Throws<InvalidDomainStateException>(() => line.FlagAsDisputed("Late dispute"));
    }

    [Fact]
    public void ReconciliationMatch_Should_Enforce_Exact_Zero_Variance_And_Batch_Invariants()
    {
        Guid statementId = Guid.NewGuid();
        Guid inv1 = Guid.NewGuid();
        Guid inv2 = Guid.NewGuid();

        Assert.Throws<InvalidDomainStateException>(() =>
            ReconciliationMatch.Create(
                statementId,
                [inv1],
                MatchStrategy.Exact,
                Money.Of(100_000m, "IDR"),
                Money.Of(99_300m, "IDR"),
                Now));

        Assert.Throws<InvalidDomainStateException>(() =>
            ReconciliationMatch.Create(
                statementId,
                [inv1, inv1],
                MatchStrategy.BatchSettlement,
                Money.Of(200_000m, "IDR"),
                Money.Of(198_600m, "IDR"),
                Now));

        ReconciliationMatch batchMatch = ReconciliationMatch.Create(
            statementId,
            [inv1, inv2],
            MatchStrategy.BatchSettlement,
            Money.Of(200_000m, "IDR"),
            Money.Of(198_600m, "IDR"),
            Now,
            "T+1 QRIS batch payout");

        Assert.Equal(2, batchMatch.InvoiceIds.Count);
        Assert.Equal(Money.Of(-1_400m, "IDR"), batchMatch.VarianceAmount);

        Guid journalId = Guid.NewGuid();
        batchMatch.AttachJournalEntry(journalId);
        Assert.Equal(journalId, batchMatch.JournalEntryId);

        Assert.Throws<InvalidDomainStateException>(() => batchMatch.AttachJournalEntry(Guid.NewGuid()));
    }
}
