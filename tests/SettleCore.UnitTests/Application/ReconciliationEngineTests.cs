using SettleCore.Application.Reconciliation;
using SettleCore.Application.Reconciliation.Models;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Reconciliation;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.UnitTests.Application;

public class ReconciliationEngineTests
{
    private static readonly DateTimeOffset Day1 = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Day2 = new(2026, 12, 19, 9, 0, 0, TimeSpan.Zero);

    private static readonly ChartOfAccountsMap Accounts = ChartOfAccountsMap.Create(
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid());

    [Fact]
    public void Execute_Should_Deduplicate_Known_And_IntraBatch_Statements_And_Ignore_Outflows()
    {
        var knownLine = ExternalStatementLine.Create(
            PaymentChannel.BankTransfer, "BT-OLD-01", new DateOnly(2026, 12, 18), Money.Of(100_000m, "IDR"), StatementDirection.Inflow);

        var dupKnown = ExternalStatementLine.Create(
            PaymentChannel.BankTransfer, "  bt-old-01 ", new DateOnly(2026, 12, 18), Money.Of(100_000m, "IDR"), StatementDirection.Inflow);

        var batchFirst = ExternalStatementLine.Create(
            PaymentChannel.Cash, "CASH-01", new DateOnly(2026, 12, 18), Money.Of(50_000m, "IDR"), StatementDirection.Inflow);
        var batchDup = ExternalStatementLine.Create(
            PaymentChannel.Cash, "CASH-01", new DateOnly(2026, 12, 18), Money.Of(50_000m, "IDR"), StatementDirection.Inflow);

        var outflow = ExternalStatementLine.Create(
            PaymentChannel.BankTransfer, "FEE-OUT-01", new DateOnly(2026, 12, 18), Money.Of(6_500m, "IDR"), StatementDirection.Outflow);

        var invoice = InternalInvoice.Create("INV-01", PaymentChannel.Cash, Money.Of(50_000m, "IDR"), Day1);

        var engine = new ReconciliationEngine();
        ReconciliationRunResult result = engine.Execute(new ReconciliationRunRequest(
            [invoice],
            [dupKnown, batchFirst, batchDup, outflow],
            new HashSet<StatementFingerprint> { knownLine.Fingerprint },
            Accounts,
            Day2));

        Assert.Equal(2, result.SkippedDuplicateStatementCount);
        Assert.Single(result.IgnoredStatements);
        Assert.Equal(StatementMatchStatus.Ignored, outflow.MatchStatus);
        Assert.Single(result.Matches);
        Assert.Equal(InvoiceStatus.Matched, invoice.Status);
    }

    [Fact]
    public void Execute_Should_Guard_Against_Ambiguous_Exact_Collisions_And_TieBreak_With_Reference()
    {
        var invA = InternalInvoice.Create("INV-A", PaymentChannel.BankTransfer, Money.Of(100_000m, "IDR"), Day1);
        var invB = InternalInvoice.Create("INV-B", PaymentChannel.BankTransfer, Money.Of(100_000m, "IDR"), Day1);

        var ambiguousStmt = ExternalStatementLine.Create(
            PaymentChannel.BankTransfer, "TRF-NO-REF", new DateOnly(2026, 12, 18), Money.Of(100_000m, "IDR"), StatementDirection.Inflow);

        var engine = new ReconciliationEngine();
        ReconciliationRunResult ambiguousResult = engine.Execute(new ReconciliationRunRequest(
            [invA, invB],
            [ambiguousStmt],
            new HashSet<StatementFingerprint>(),
            Accounts,
            Day2));

        Assert.Empty(ambiguousResult.Matches);
        Assert.Single(ambiguousResult.DisputedStatements);
        Assert.Equal(StatementMatchStatus.Disputed, ambiguousStmt.MatchStatus);
        Assert.Equal(InvoiceStatus.Unmatched, invA.Status);
        Assert.Equal(InvoiceStatus.Unmatched, invB.Status);
        Assert.NotEmpty(ambiguousResult.Warnings);

        var tieBreakStmt = ExternalStatementLine.Create(
            PaymentChannel.BankTransfer, "TRF FOR INV-B", new DateOnly(2026, 12, 18), Money.Of(100_000m, "IDR"), StatementDirection.Inflow);

        ReconciliationRunResult resolvedResult = engine.Execute(new ReconciliationRunRequest(
            [invA, invB],
            [tieBreakStmt],
            new HashSet<StatementFingerprint>(),
            Accounts,
            Day2));

        Assert.Single(resolvedResult.Matches);
        Assert.Equal(InvoiceStatus.Unmatched, invA.Status);
        Assert.Equal(InvoiceStatus.Matched, invB.Status);
    }

    [Fact]
    public void Execute_Should_Match_Qris_Mdr_And_Post_Three_Line_Journal()
    {
        var invoice = InternalInvoice.Create("INV-QRIS-01", PaymentChannel.Qris, Money.Of(100_000m, "IDR"), Day1);
        var stmt = ExternalStatementLine.Create(
            PaymentChannel.Qris, "QRIS-SETTLE-01", new DateOnly(2026, 12, 19), Money.Of(99_300m, "IDR"), StatementDirection.Inflow);

        var engine = new ReconciliationEngine();
        ReconciliationRunResult result = engine.Execute(new ReconciliationRunRequest(
            [invoice],
            [stmt],
            new HashSet<StatementFingerprint>(),
            Accounts,
            Day2));

        ReconciliationMatch match = Assert.Single(result.Matches);
        Assert.Equal(MatchStrategy.MdrTolerance, match.Strategy);
        Assert.Equal(Money.Of(-700m, "IDR"), match.VarianceAmount);
        Assert.Equal(InvoiceStatus.MatchedWithVariance, invoice.Status);
        Assert.NotNull(match.JournalEntryId);
        Assert.Single(result.GeneratedJournalEntries);
        Assert.Equal(3, result.GeneratedJournalEntries[0].Lines.Count);
    }

    [Fact]
    public void Execute_Should_Match_Unique_Code_Variance_On_BankTransfer()
    {
        var invoice = InternalInvoice.Create("INV-BT-01", PaymentChannel.BankTransfer, Money.Of(150_000m, "IDR"), Day1);
        var stmt = ExternalStatementLine.Create(
            PaymentChannel.BankTransfer, "BT-UNIQUE-01", new DateOnly(2026, 12, 18), Money.Of(150_214m, "IDR"), StatementDirection.Inflow);

        var engine = new ReconciliationEngine();
        ReconciliationRunResult result = engine.Execute(new ReconciliationRunRequest(
            [invoice],
            [stmt],
            new HashSet<StatementFingerprint>(),
            Accounts,
            Day2));

        ReconciliationMatch match = Assert.Single(result.Matches);
        Assert.Equal(MatchStrategy.UniqueCodeVariance, match.Strategy);
        Assert.Equal(Money.Of(214m, "IDR"), match.VarianceAmount);
        Assert.Equal(InvoiceStatus.MatchedWithVariance, invoice.Status);
        Assert.Equal(3, result.GeneratedJournalEntries[0].Lines.Count);
    }

    [Fact]
    public void Execute_Should_Match_TPlus1_Batch_Settlement_ManyToOne()
    {
        var inv1 = InternalInvoice.Create("INV-B1", PaymentChannel.Qris, Money.Of(50_000m, "IDR"), Day1);
        var inv2 = InternalInvoice.Create("INV-B2", PaymentChannel.Qris, Money.Of(75_000m, "IDR"), Day1);
        var inv3 = InternalInvoice.Create("INV-B3", PaymentChannel.Qris, Money.Of(100_000m, "IDR"), Day1);

        // Gross = 225,000; 0.7% MDR = 1,575; Net = 223,425
        var batchStmt = ExternalStatementLine.Create(
            PaymentChannel.Qris, "QRIS-BATCH-DAY2", new DateOnly(2026, 12, 19), Money.Of(223_425m, "IDR"), StatementDirection.Inflow);

        var engine = new ReconciliationEngine();
        ReconciliationRunResult result = engine.Execute(new ReconciliationRunRequest(
            [inv1, inv2, inv3],
            [batchStmt],
            new HashSet<StatementFingerprint>(),
            Accounts,
            Day2));

        ReconciliationMatch match = Assert.Single(result.Matches);
        Assert.Equal(MatchStrategy.BatchSettlement, match.Strategy);
        Assert.Equal(3, match.InvoiceIds.Count);
        Assert.Equal(Money.Of(225_000m, "IDR"), match.ExpectedGrossTotal);
        Assert.Equal(Money.Of(223_425m, "IDR"), match.ActualSettledAmount);
        Assert.Equal(Money.Of(-1_575m, "IDR"), match.VarianceAmount);
        Assert.All(new[] { inv1, inv2, inv3 }, inv => Assert.Equal(InvoiceStatus.MatchedWithVariance, inv.Status));
    }

    [Fact]
    public void Execute_Should_Handle_Partial_Payment_And_Unknown_Disputes_In_Mixed_Run()
    {
        var partialInv = InternalInvoice.Create("INV-PART-100", PaymentChannel.BankTransfer, Money.Of(150_000m, "IDR"), Day1);
        var exactInv = InternalInvoice.Create("INV-EXACT-200", PaymentChannel.VirtualAccount, Money.Of(80_000m, "IDR"), Day1);

        var partialStmt = ExternalStatementLine.Create(
            PaymentChannel.BankTransfer, "PAYMENT INV-PART-100", new DateOnly(2026, 12, 18), Money.Of(100_000m, "IDR"), StatementDirection.Inflow);
        var exactStmt = ExternalStatementLine.Create(
            PaymentChannel.VirtualAccount, "VA-200", new DateOnly(2026, 12, 18), Money.Of(80_000m, "IDR"), StatementDirection.Inflow);
        var unknownStmt = ExternalStatementLine.Create(
            PaymentChannel.BankTransfer, "UNKNOWN-999", new DateOnly(2026, 12, 18), Money.Of(42_000m, "IDR"), StatementDirection.Inflow);

        var engine = new ReconciliationEngine();
        ReconciliationRunResult result = engine.Execute(new ReconciliationRunRequest(
            [partialInv, exactInv],
            [partialStmt, exactStmt, unknownStmt],
            new HashSet<StatementFingerprint>(),
            Accounts,
            Day2));

        Assert.Equal(2, result.Matches.Count);
        Assert.Equal(2, result.GeneratedJournalEntries.Count);
        Assert.Single(result.DisputedStatements);
        Assert.Equal(StatementMatchStatus.Disputed, unknownStmt.MatchStatus);

        Assert.Equal(InvoiceStatus.PartiallySettled, partialInv.Status);
        Assert.Equal(Money.Of(50_000m, "IDR"), partialInv.RemainingAmount);
        Assert.Equal(InvoiceStatus.Matched, exactInv.Status);
    }
}
