using SettleCore.Application.Reconciliation;
using SettleCore.Application.Reconciliation.Models;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Common.Exceptions;
using SettleCore.Domain.Ledger;
using SettleCore.Domain.Reconciliation;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.UnitTests.Application;

public class DisputeResolutionServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 14, 0, 0, TimeSpan.Zero);

    private static readonly ChartOfAccountsMap Accounts = ChartOfAccountsMap.Create(
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid());

    [Fact]
    public void ResolveManuallyWithVariance_Should_Default_Shortfall_To_WriteOffExpense_5200()
    {
        var invoice = InternalInvoice.Create("INV/2026/12/0101", PaymentChannel.BankTransfer, Money.Of(100_000m, "IDR"), Now.AddDays(-1));
        var statement = ExternalStatementLine.Create(
            PaymentChannel.BankTransfer, "TRF/BRI/261220/8821-UNREF", new DateOnly(2026, 12, 20), Money.Of(98_000m, "IDR"), StatementDirection.Inflow);
        statement.FlagAsDisputed("Unmatched statement");

        var service = new DisputeResolutionService();
        (ReconciliationMatch match, JournalEntry journal) = service.ResolveManuallyWithVariance(
            statement,
            [invoice],
            "Customer deducted Rp2,000 bank admin fee",
            Accounts,
            Now);

        Assert.Equal(MatchStrategy.ManualResolution, match.Strategy);
        Assert.Equal(journal.Id, match.JournalEntryId);
        Assert.Equal(StatementMatchStatus.Matched, statement.MatchStatus);
        Assert.Equal(InvoiceStatus.MatchedWithVariance, invoice.Status);
        Assert.Equal(Money.Of(100_000m, "IDR"), journal.TotalDebits);
        Assert.Equal(Money.Of(100_000m, "IDR"), journal.TotalCredits);
        Assert.Contains(journal.Lines, l =>
            l.AccountId == Accounts.WriteOffExpenseAccountId &&
            l.Side == EntrySide.Debit &&
            l.Amount.Amount == 2_000m);
        Assert.DoesNotContain(journal.Lines, l => l.AccountId == Accounts.MdrExpenseAccountId);
    }

    [Fact]
    public void ResolveManuallyWithVariance_With_Explicit_5100_Should_Debit_MdrExpense()
    {
        var invoice = InternalInvoice.Create("INV/2026/12/0102", PaymentChannel.Qris, Money.Of(100_000m, "IDR"), Now.AddDays(-1));
        var statement = ExternalStatementLine.Create(
            PaymentChannel.Qris, "QRIS/20261220/GOPAY-1102", new DateOnly(2026, 12, 20), Money.Of(99_000m, "IDR"), StatementDirection.Inflow);
        statement.FlagAsDisputed("MDR rate discrepancy");

        var service = new DisputeResolutionService();
        (_, JournalEntry journal) = service.ResolveManuallyWithVariance(
            statement,
            [invoice],
            "Acquirer promo MDR surcharge",
            Accounts,
            Now,
            shortfallAccountCode: "5100");

        Assert.Equal(Money.Of(100_000m, "IDR"), journal.TotalDebits);
        Assert.Equal(Money.Of(100_000m, "IDR"), journal.TotalCredits);
        Assert.Contains(journal.Lines, l =>
            l.AccountId == Accounts.MdrExpenseAccountId &&
            l.Side == EntrySide.Debit &&
            l.Amount.Amount == 1_000m);
        Assert.DoesNotContain(journal.Lines, l => l.AccountId == Accounts.WriteOffExpenseAccountId);
    }

    [Theory]
    [InlineData("1010")]
    [InlineData("9999")]
    [InlineData("")]
    public void ResolveManuallyWithVariance_Should_Reject_Invalid_ShortfallAccountCode(string invalidCode)
    {
        var invoice = InternalInvoice.Create("INV/2026/12/0103", PaymentChannel.BankTransfer, Money.Of(100_000m, "IDR"), Now.AddDays(-1));
        var statement = ExternalStatementLine.Create(
            PaymentChannel.BankTransfer, "TRF/BCA/261220/3311", new DateOnly(2026, 12, 20), Money.Of(95_000m, "IDR"), StatementDirection.Inflow);
        statement.FlagAsDisputed("Shortfall");

        var service = new DisputeResolutionService();

        Assert.Throws<ArgumentException>(() =>
            service.ResolveManuallyWithVariance(
                statement,
                [invoice],
                "Shortfall test",
                Accounts,
                Now,
                invalidCode));
    }

    [Fact]
    public void ReversePostedJournal_Should_Create_Reversal_And_Reject_Double_Reversal()
    {
        var original = JournalEntry.Post(
            "STL-TEST001",
            "Original settlement",
            Now,
            [
                JournalLine.Debit(Accounts.CashBankAccountId, Money.Of(100_000m, "IDR")),
                JournalLine.Credit(Accounts.AccountsReceivableAccountId, Money.Of(100_000m, "IDR"))
            ]);

        var service = new DisputeResolutionService();
        JournalEntry reversal = service.ReversePostedJournal(original, "Wrong invoice linked", Now.AddHours(1));

        Assert.True(reversal.IsReversal);
        Assert.Equal(original.Id, reversal.ReversesEntryId);
        Assert.Equal("REV-STL-TEST001", reversal.ReferenceCode);

        Assert.Throws<InvalidDomainStateException>(() =>
            service.ReversePostedJournal(reversal, "Double reversal", Now.AddHours(2)));
    }

    [Fact]
    public void WriteOffInvoice_Should_Transition_Invoice_And_Post_WriteOff_Journal()
    {
        var invoice = InternalInvoice.Create("INV/2026/12/0104", PaymentChannel.Cash, Money.Of(75_000m, "IDR"), Now.AddDays(-10));
        invoice.ApplySettlement(Money.Of(25_000m, "IDR"));

        var service = new DisputeResolutionService();
        JournalEntry journal = service.WriteOffInvoice(invoice, "Unrecoverable short cash", Accounts, Now);

        Assert.Equal(InvoiceStatus.WrittenOff, invoice.Status);
        Assert.Equal(Money.Of(50_000m, "IDR"), journal.TotalDebits);
        Assert.Equal(Money.Of(50_000m, "IDR"), journal.TotalCredits);
    }
}
