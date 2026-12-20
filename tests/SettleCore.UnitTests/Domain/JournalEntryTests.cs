using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Common.Exceptions;
using SettleCore.Domain.Ledger;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.UnitTests.Domain;

public class JournalEntryTests
{
    private static readonly Guid CashAccountId = Guid.NewGuid();
    private static readonly Guid MdrExpenseAccountId = Guid.NewGuid();
    private static readonly Guid ReceivableAccountId = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Post_Should_Create_Balanced_Three_Line_Qris_Mdr_Journal()
    {
        List<JournalLine> lines =
        [
            JournalLine.Debit(CashAccountId, Money.Of(99_300m, "IDR"), "Net QRIS payout"),
            JournalLine.Debit(MdrExpenseAccountId, Money.Of(700m, "IDR"), "0.7% MDR fee"),
            JournalLine.Credit(ReceivableAccountId, Money.Of(100_000m, "IDR"), "Clear QRIS receivable")
        ];

        JournalEntry entry = JournalEntry.Post("JRN-001", "QRIS settlement INV-001", Now, lines);

        // Mutating caller list must not mutate posted journal entry
        lines.Clear();

        Assert.Equal(3, entry.Lines.Count);
        Assert.Equal(Money.Of(100_000m, "IDR"), entry.TotalDebits);
        Assert.Equal(Money.Of(100_000m, "IDR"), entry.TotalCredits);
        Assert.False(entry.IsReversal);
        Assert.Null(entry.ReversesEntryId);
    }

    [Fact]
    public void Post_Should_Reject_Unbalanced_Lines()
    {
        JournalLine[] lines =
        [
            JournalLine.Debit(CashAccountId, Money.Of(99_300m, "IDR")),
            JournalLine.Credit(ReceivableAccountId, Money.Of(100_000m, "IDR"))
        ];

        UnbalancedJournalException ex = Assert.Throws<UnbalancedJournalException>(() =>
            JournalEntry.Post("JRN-002", "Unbalanced entry", Now, lines));
        Assert.Equal("UNBALANCED_JOURNAL", ex.Code);
    }

    [Fact]
    public void Post_Should_Reject_Fewer_Than_Two_Lines()
    {
        JournalLine[] lines = [JournalLine.Debit(CashAccountId, Money.Of(100_000m, "IDR"))];

        Assert.Throws<UnbalancedJournalException>(() =>
            JournalEntry.Post("JRN-003", "Single line", Now, lines));
    }

    [Fact]
    public void Post_Should_Reject_Mixed_Currencies()
    {
        JournalLine[] lines =
        [
            JournalLine.Debit(CashAccountId, Money.Of(100m, "IDR")),
            JournalLine.Credit(ReceivableAccountId, Money.Of(100m, "USD"))
        ];

        Assert.Throws<CurrencyMismatchException>(() =>
            JournalEntry.Post("JRN-004", "Mixed currency", Now, lines));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-500)]
    public void JournalLine_Should_Reject_Zero_Or_Negative_Amounts(decimal amount)
    {
        Assert.Throws<InvalidMoneyException>(() =>
            JournalLine.Debit(CashAccountId, Money.Of(amount, "IDR")));
        Assert.Throws<InvalidMoneyException>(() =>
            JournalLine.Credit(ReceivableAccountId, Money.Of(amount, "IDR")));
    }

    [Fact]
    public void CreateReversal_Should_Swap_Sides_Preserve_Balance_And_Link_Original()
    {
        JournalEntry original = JournalEntry.Post(
            "JRN-010",
            "Original posting",
            Now,
            [
                JournalLine.Debit(CashAccountId, Money.Of(99_300m, "IDR")),
                JournalLine.Debit(MdrExpenseAccountId, Money.Of(700m, "IDR")),
                JournalLine.Credit(ReceivableAccountId, Money.Of(100_000m, "IDR"))
            ]);

        JournalEntry reversal = original.CreateReversal("JRN-010-REV", "Duplicate settlement", Now.AddHours(1));

        Assert.True(reversal.IsReversal);
        Assert.Equal(original.Id, reversal.ReversesEntryId);
        Assert.Equal(original.TotalDebits, reversal.TotalDebits);
        Assert.Equal(original.TotalCredits, reversal.TotalCredits);
        Assert.Equal(EntrySide.Credit, reversal.Lines[0].Side);
        Assert.Equal(EntrySide.Credit, reversal.Lines[1].Side);
        Assert.Equal(EntrySide.Debit, reversal.Lines[2].Side);
    }

    [Fact]
    public void CreateReversal_Should_Reject_Reversing_A_Reversal_Or_Empty_Reason()
    {
        JournalEntry original = JournalEntry.Post(
            "JRN-011",
            "Original",
            Now,
            [
                JournalLine.Debit(CashAccountId, Money.Of(50_000m, "IDR")),
                JournalLine.Credit(ReceivableAccountId, Money.Of(50_000m, "IDR"))
            ]);

        Assert.Throws<InvalidDomainStateException>(() =>
            original.CreateReversal("JRN-011-REV", "   ", Now.AddMinutes(5)));

        JournalEntry reversal = original.CreateReversal("JRN-011-REV", "Correction", Now.AddMinutes(5));

        Assert.Throws<InvalidDomainStateException>(() =>
            reversal.CreateReversal("JRN-011-REV2", "Double reversal", Now.AddMinutes(10)));
    }

    [Fact]
    public void Account_Should_Expose_NormalBalance_And_Deactivate_Safely()
    {
        Account cash = Account.Create("1010", "Cash in Bank", AccountType.Asset, "idr");
        Account revenue = Account.Create("4010", "Sales Revenue", AccountType.Revenue, "IDR");

        Assert.Equal(EntrySide.Debit, cash.NormalBalance);
        Assert.Equal(EntrySide.Credit, revenue.NormalBalance);
        Assert.True(cash.IsActive);

        cash.Deactivate();
        Assert.False(cash.IsActive);
    }
}
