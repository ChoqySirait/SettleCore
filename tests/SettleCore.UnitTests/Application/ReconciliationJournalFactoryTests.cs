using SettleCore.Application.Ledger;
using SettleCore.Application.Reconciliation.Models;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Ledger;
using SettleCore.Domain.Reconciliation;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.UnitTests.Application;

public class ReconciliationJournalFactoryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

    private static readonly ChartOfAccountsMap Accounts = ChartOfAccountsMap.Create(
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid());

    [Fact]
    public void CreateSettlementJournal_Exact_Should_Create_Two_Line_Balanced_Entry()
    {
        var match = ReconciliationMatch.Create(
            Guid.NewGuid(),
            [Guid.NewGuid()],
            MatchStrategy.Exact,
            Money.Of(100_000m, "IDR"),
            Money.Of(100_000m, "IDR"),
            Now);

        var factory = new ReconciliationJournalFactory();
        JournalEntry entry = factory.CreateSettlementJournal(match, Accounts, Now);

        Assert.Equal(2, entry.Lines.Count);
        Assert.Equal(Money.Of(100_000m, "IDR"), entry.TotalDebits);
        Assert.Equal(Money.Of(100_000m, "IDR"), entry.TotalCredits);
        Assert.Contains(entry.Lines, l => l.AccountId == Accounts.CashBankAccountId && l.Side == EntrySide.Debit && l.Amount.Amount == 100_000m);
        Assert.Contains(entry.Lines, l => l.AccountId == Accounts.AccountsReceivableAccountId && l.Side == EntrySide.Credit && l.Amount.Amount == 100_000m);
    }

    [Fact]
    public void CreateSettlementJournal_Mdr_Should_Create_Three_Line_Entry_With_MdrExpense()
    {
        var match = ReconciliationMatch.Create(
            Guid.NewGuid(),
            [Guid.NewGuid()],
            MatchStrategy.MdrTolerance,
            Money.Of(100_000m, "IDR"),
            Money.Of(99_300m, "IDR"),
            Now);

        var factory = new ReconciliationJournalFactory();
        JournalEntry entry = factory.CreateSettlementJournal(match, Accounts, Now);

        Assert.Equal(3, entry.Lines.Count);
        Assert.Equal(Money.Of(100_000m, "IDR"), entry.TotalDebits);
        Assert.Equal(Money.Of(100_000m, "IDR"), entry.TotalCredits);
        Assert.Contains(entry.Lines, l => l.AccountId == Accounts.CashBankAccountId && l.Side == EntrySide.Debit && l.Amount.Amount == 99_300m);
        Assert.Contains(entry.Lines, l => l.AccountId == Accounts.MdrExpenseAccountId && l.Side == EntrySide.Debit && l.Amount.Amount == 700m);
        Assert.Contains(entry.Lines, l => l.AccountId == Accounts.AccountsReceivableAccountId && l.Side == EntrySide.Credit && l.Amount.Amount == 100_000m);
    }

    [Fact]
    public void CreateSettlementJournal_UniqueCode_Should_Create_Three_Line_Entry_With_VarianceIncome()
    {
        var match = ReconciliationMatch.Create(
            Guid.NewGuid(),
            [Guid.NewGuid()],
            MatchStrategy.UniqueCodeVariance,
            Money.Of(150_000m, "IDR"),
            Money.Of(150_214m, "IDR"),
            Now);

        var factory = new ReconciliationJournalFactory();
        JournalEntry entry = factory.CreateSettlementJournal(match, Accounts, Now);

        Assert.Equal(3, entry.Lines.Count);
        Assert.Equal(Money.Of(150_214m, "IDR"), entry.TotalDebits);
        Assert.Equal(Money.Of(150_214m, "IDR"), entry.TotalCredits);
        Assert.Contains(entry.Lines, l => l.AccountId == Accounts.CashBankAccountId && l.Side == EntrySide.Debit && l.Amount.Amount == 150_214m);
        Assert.Contains(entry.Lines, l => l.AccountId == Accounts.AccountsReceivableAccountId && l.Side == EntrySide.Credit && l.Amount.Amount == 150_000m);
        Assert.Contains(entry.Lines, l => l.AccountId == Accounts.VarianceIncomeAccountId && l.Side == EntrySide.Credit && l.Amount.Amount == 214m);
    }

    [Fact]
    public void CreateSettlementJournal_PartialSettlement_Should_Book_Only_Settled_Amount()
    {
        var match = ReconciliationMatch.Create(
            Guid.NewGuid(),
            [Guid.NewGuid()],
            MatchStrategy.PartialSettlement,
            Money.Of(150_000m, "IDR"),
            Money.Of(100_000m, "IDR"),
            Now);

        var factory = new ReconciliationJournalFactory();
        JournalEntry entry = factory.CreateSettlementJournal(match, Accounts, Now);

        Assert.Equal(2, entry.Lines.Count);
        Assert.Equal(Money.Of(100_000m, "IDR"), entry.TotalDebits);
        Assert.Equal(Money.Of(100_000m, "IDR"), entry.TotalCredits);
        Assert.DoesNotContain(entry.Lines, l => l.AccountId == Accounts.MdrExpenseAccountId);
    }

    [Fact]
    public void CreateWriteOffJournal_Should_Debit_WriteOffExpense_And_Credit_AccountsReceivable()
    {
        var invoice = InternalInvoice.Create("INV-WO-01", PaymentChannel.Cash, Money.Of(50_000m, "IDR"), Now);
        var factory = new ReconciliationJournalFactory();

        JournalEntry entry = factory.CreateWriteOffJournal(
            invoice,
            Money.Of(50_000m, "IDR"),
            "Confirmed uncollectible",
            Accounts,
            Now);

        Assert.Equal("WO-INV-WO-01", entry.ReferenceCode);
        Assert.Equal(Money.Of(50_000m, "IDR"), entry.TotalDebits);
        Assert.Contains(entry.Lines, l => l.AccountId == Accounts.WriteOffExpenseAccountId && l.Side == EntrySide.Debit);
        Assert.Contains(entry.Lines, l => l.AccountId == Accounts.AccountsReceivableAccountId && l.Side == EntrySide.Credit);
    }
}
