using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Common.Exceptions;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Domain.Ledger;

/// <summary>
/// Strictly append-only double-entry journal aggregate root.
/// </summary>
public sealed class JournalEntry
{
    private readonly List<JournalLine> _lines = [];

    public Guid Id { get; }
    public string ReferenceCode { get; }
    public DateTimeOffset PostedAtUtc { get; }
    public string Description { get; }
    public Guid? ReversesEntryId { get; }
    public IReadOnlyList<JournalLine> Lines => _lines.AsReadOnly();

    public Money TotalDebits => SumBySide(EntrySide.Debit);
    public Money TotalCredits => SumBySide(EntrySide.Credit);
    public bool IsReversal => ReversesEntryId.HasValue;

    private JournalEntry()
    {
        ReferenceCode = null!;
        Description = null!;
    }

    private JournalEntry(
        Guid id,
        string referenceCode,
        string description,
        DateTimeOffset postedAtUtc,
        Guid? reversesEntryId,
        IEnumerable<JournalLine> lines)
    {
        Id = id;
        ReferenceCode = referenceCode;
        Description = description;
        PostedAtUtc = postedAtUtc;
        ReversesEntryId = reversesEntryId;
        _lines.AddRange(lines);
    }

    private Money SumBySide(EntrySide side)
    {
        if (_lines.Count == 0)
        {
            return default;
        }

        Money total = Money.Zero(_lines[0].Amount.Currency);
        foreach (JournalLine line in _lines)
        {
            if (line.Side == side)
            {
                total += line.Amount;
            }
        }

        return total;
    }

    public static JournalEntry Post(
        string referenceCode,
        string description,
        DateTimeOffset postedAtUtc,
        IEnumerable<JournalLine> lines)
        => CreateValidated(referenceCode, description, postedAtUtc, reversesEntryId: null, lines);

    public JournalEntry CreateReversal(string newReferenceCode, string reason, DateTimeOffset reversedAtUtc)
    {
        if (IsReversal)
        {
            throw new InvalidDomainStateException("Cannot reverse a journal entry that is already a reversal.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new InvalidDomainStateException("A non-empty reason is required to reverse a journal entry.");
        }

        IEnumerable<JournalLine> reversedLines = Lines.Select(line =>
            line.Side == EntrySide.Debit
                ? JournalLine.Credit(line.AccountId, line.Amount, line.Memo)
                : JournalLine.Debit(line.AccountId, line.Amount, line.Memo));

        return CreateValidated(
            newReferenceCode,
            $"Reversal of {ReferenceCode}: {reason.Trim()}",
            reversedAtUtc,
            reversesEntryId: Id,
            reversedLines);
    }

    private static JournalEntry CreateValidated(
        string referenceCode,
        string description,
        DateTimeOffset postedAtUtc,
        Guid? reversesEntryId,
        IEnumerable<JournalLine> lines)
    {
        if (string.IsNullOrWhiteSpace(referenceCode))
        {
            throw new InvalidDomainStateException("Journal entry reference code cannot be empty or whitespace.");
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            throw new InvalidDomainStateException("Journal entry description cannot be empty or whitespace.");
        }

        ArgumentNullException.ThrowIfNull(lines);

        JournalLine[] lineArray = lines.ToArray();
        if (lineArray.Length < 2)
        {
            throw new UnbalancedJournalException("A journal entry must contain at least 2 lines.");
        }

        string currency = lineArray[0].Amount.Currency;
        Money totalDebits = Money.Zero(currency);
        Money totalCredits = Money.Zero(currency);

        foreach (JournalLine line in lineArray)
        {
            if (!string.Equals(line.Amount.Currency, currency, StringComparison.Ordinal))
            {
                throw new CurrencyMismatchException(currency, line.Amount.Currency);
            }

            if (line.Side == EntrySide.Debit)
            {
                totalDebits += line.Amount;
            }
            else
            {
                totalCredits += line.Amount;
            }
        }

        if (totalDebits != totalCredits || !totalDebits.IsPositive)
        {
            throw new UnbalancedJournalException(
                $"Journal entry is unbalanced: debits ({totalDebits}) do not equal credits ({totalCredits}).");
        }

        return new JournalEntry(
            Guid.NewGuid(),
            referenceCode.Trim(),
            description.Trim(),
            postedAtUtc,
            reversesEntryId,
            lineArray);
    }
}
