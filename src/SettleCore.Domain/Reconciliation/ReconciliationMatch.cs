using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Common.Exceptions;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Domain.Reconciliation;

public sealed class ReconciliationMatch
{
    public Guid Id { get; }
    public Guid StatementLineId { get; }
    public IReadOnlyList<Guid> InvoiceIds { get; private set; }
    public MatchStrategy Strategy { get; }
    public Money ExpectedGrossTotal { get; }
    public Money ActualSettledAmount { get; }
    public Money VarianceAmount { get; private set; }
    public Guid? JournalEntryId { get; private set; }
    public DateTimeOffset MatchedAtUtc { get; }
    public string? Notes { get; }

    private ReconciliationMatch()
    {
        InvoiceIds = [];
    }

    private ReconciliationMatch(
        Guid id,
        Guid statementLineId,
        IReadOnlyList<Guid> invoiceIds,
        MatchStrategy strategy,
        Money expectedGrossTotal,
        Money actualSettledAmount,
        Money varianceAmount,
        DateTimeOffset matchedAtUtc,
        string? notes)
    {
        Id = id;
        StatementLineId = statementLineId;
        InvoiceIds = invoiceIds;
        Strategy = strategy;
        ExpectedGrossTotal = expectedGrossTotal;
        ActualSettledAmount = actualSettledAmount;
        VarianceAmount = varianceAmount;
        MatchedAtUtc = matchedAtUtc;
        Notes = notes;
    }

    public static ReconciliationMatch Create(
        Guid statementLineId,
        IEnumerable<Guid> invoiceIds,
        MatchStrategy strategy,
        Money expectedGrossTotal,
        Money actualSettledAmount,
        DateTimeOffset matchedAtUtc,
        string? notes = null)
    {
        if (statementLineId == Guid.Empty)
        {
            throw new InvalidDomainStateException("StatementLineId cannot be empty.");
        }

        ArgumentNullException.ThrowIfNull(invoiceIds);
        Guid[] invoiceIdArray = invoiceIds.ToArray();

        if (invoiceIdArray.Length == 0)
        {
            throw new InvalidDomainStateException("A reconciliation match must reference at least one invoice.");
        }

        HashSet<Guid> seenIds = new(invoiceIdArray.Length);
        foreach (Guid invoiceId in invoiceIdArray)
        {
            if (invoiceId == Guid.Empty)
            {
                throw new InvalidDomainStateException("InvoiceIds cannot contain Guid.Empty.");
            }

            if (!seenIds.Add(invoiceId))
            {
                throw new InvalidDomainStateException($"Duplicate invoice ID '{invoiceId}' in reconciliation match.");
            }
        }

        if (!expectedGrossTotal.IsPositive)
        {
            throw new InvalidMoneyException("Expected gross total must be strictly positive.");
        }

        if (!actualSettledAmount.IsPositive)
        {
            throw new InvalidMoneyException("Actual settled amount must be strictly positive.");
        }

        expectedGrossTotal.EnsureSameCurrency(actualSettledAmount);

        Money variance = actualSettledAmount - expectedGrossTotal;
        if (strategy == MatchStrategy.Exact && !variance.IsZero)
        {
            throw new InvalidDomainStateException(
                $"Exact match strategy requires zero variance, but found {variance}.");
        }

        string? normalizedNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();

        return new ReconciliationMatch(
            Guid.NewGuid(),
            statementLineId,
            Array.AsReadOnly(invoiceIdArray),
            strategy,
            expectedGrossTotal,
            actualSettledAmount,
            variance,
            matchedAtUtc,
            normalizedNotes);
    }

    public void AttachJournalEntry(Guid journalEntryId)
    {
        if (journalEntryId == Guid.Empty)
        {
            throw new InvalidDomainStateException("JournalEntryId cannot be empty.");
        }

        if (JournalEntryId.HasValue)
        {
            throw new InvalidDomainStateException(
                $"Reconciliation match '{Id}' already has journal entry '{JournalEntryId.Value}' attached.");
        }

        JournalEntryId = journalEntryId;
    }
}
