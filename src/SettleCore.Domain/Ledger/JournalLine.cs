using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Common.Exceptions;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Domain.Ledger;

public sealed record JournalLine
{
    public Guid AccountId { get; }
    public EntrySide Side { get; }
    public Money Amount { get; }
    public string? Memo { get; }

    private JournalLine()
    {
    }

    private JournalLine(Guid accountId, EntrySide side, Money amount, string? memo)
    {
        AccountId = accountId;
        Side = side;
        Amount = amount;
        Memo = memo;
    }

    public static JournalLine Debit(Guid accountId, Money amount, string? memo = null)
        => Create(accountId, EntrySide.Debit, amount, memo);

    public static JournalLine Credit(Guid accountId, Money amount, string? memo = null)
        => Create(accountId, EntrySide.Credit, amount, memo);

    private static JournalLine Create(Guid accountId, EntrySide side, Money amount, string? memo)
    {
        if (accountId == Guid.Empty)
        {
            throw new InvalidDomainStateException("Journal line AccountId cannot be empty.");
        }

        if (!amount.IsPositive)
        {
            throw new InvalidMoneyException("Journal line amount must be strictly positive.");
        }

        string? normalizedMemo = string.IsNullOrWhiteSpace(memo) ? null : memo.Trim();
        return new JournalLine(accountId, side, amount, normalizedMemo);
    }
}
