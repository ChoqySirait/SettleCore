using SettleCore.Application.Ledger;
using SettleCore.Application.Reconciliation.Models;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Common.Exceptions;
using SettleCore.Domain.Ledger;
using SettleCore.Domain.Reconciliation;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Application.Reconciliation;

public sealed class DisputeResolutionService
{
    public const string DefaultShortfallAccountCode = "5200";
    public const string MdrShortfallAccountCode = "5100";

    private readonly ReconciliationJournalFactory _journalFactory;

    public DisputeResolutionService(ReconciliationJournalFactory? journalFactory = null)
    {
        _journalFactory = journalFactory ?? new ReconciliationJournalFactory();
    }

    public (ReconciliationMatch Match, JournalEntry JournalEntry) ResolveManuallyWithVariance(
        ExternalStatementLine statementLine,
        IReadOnlyCollection<InternalInvoice> invoices,
        string auditReason,
        ChartOfAccountsMap accounts,
        DateTimeOffset resolvedAtUtc,
        string? shortfallAccountCode = null)
    {
        ArgumentNullException.ThrowIfNull(statementLine);
        ArgumentNullException.ThrowIfNull(invoices);
        ArgumentNullException.ThrowIfNull(accounts);

        Guid shortfallAccountId = ResolveShortfallAccountId(shortfallAccountCode, accounts);

        if (string.IsNullOrWhiteSpace(auditReason))
        {
            throw new InvalidDomainStateException("A non-empty audit reason is required for manual dispute resolution.");
        }

        if (invoices.Count == 0)
        {
            throw new InvalidDomainStateException("At least one invoice is required for manual dispute resolution.");
        }

        if (statementLine.MatchStatus is not (StatementMatchStatus.Unmatched or StatementMatchStatus.Disputed))
        {
            throw new InvalidDomainStateException(
                $"Statement line '{statementLine.ExternalReference}' cannot be resolved from status '{statementLine.MatchStatus}'.");
        }

        string normalizedReason = auditReason.Trim();
        Money expectedGrossTotal = Money.Zero(statementLine.Amount.Currency);
        foreach (InternalInvoice invoice in invoices)
        {
            statementLine.Amount.EnsureSameCurrency(invoice.RemainingAmount);
            expectedGrossTotal += invoice.RemainingAmount;
        }

        if (invoices.Count == 1)
        {
            InternalInvoice singleInvoice = invoices.First();
            if (statementLine.Amount == singleInvoice.RemainingAmount)
            {
                singleInvoice.ApplySettlement(statementLine.Amount);
            }
            else
            {
                singleInvoice.MarkMatchedWithVariance(statementLine.Amount, normalizedReason);
            }
        }
        else
        {
            foreach (InternalInvoice invoice in invoices)
            {
                invoice.MarkMatchedWithVariance(invoice.RemainingAmount, $"Manual resolution: {normalizedReason}");
            }
        }

        statementLine.MarkMatched();

        var match = ReconciliationMatch.Create(
            statementLine.Id,
            invoices.Select(i => i.Id),
            MatchStrategy.ManualResolution,
            expectedGrossTotal,
            statementLine.Amount,
            resolvedAtUtc,
            normalizedReason);

        JournalEntry journal = _journalFactory.CreateSettlementJournal(
            match,
            accounts,
            resolvedAtUtc,
            shortfallAccountId);
        match.AttachJournalEntry(journal.Id);

        return (match, journal);
    }

    private static Guid ResolveShortfallAccountId(string? shortfallAccountCode, ChartOfAccountsMap accounts)
    {
        string normalized = shortfallAccountCode is null
            ? DefaultShortfallAccountCode
            : shortfallAccountCode.Trim();

        return normalized switch
        {
            DefaultShortfallAccountCode => accounts.WriteOffExpenseAccountId,
            MdrShortfallAccountCode => accounts.MdrExpenseAccountId,
            _ => throw new ArgumentException(
                $"Invalid shortfall account code '{shortfallAccountCode}'. Allowed values are '{MdrShortfallAccountCode}' (Payment Gateway MDR Expense) or '{DefaultShortfallAccountCode}' (Uncollectible Write-Off Expense).",
                nameof(shortfallAccountCode))
        };
    }

    public JournalEntry ReversePostedJournal(
        JournalEntry originalEntry,
        string reason,
        DateTimeOffset reversedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(originalEntry);

        string reversalRef = $"REV-{originalEntry.ReferenceCode}";
        return originalEntry.CreateReversal(reversalRef, reason, reversedAtUtc);
    }

    public JournalEntry WriteOffInvoice(
        InternalInvoice invoice,
        string reason,
        ChartOfAccountsMap accounts,
        DateTimeOffset postedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        ArgumentNullException.ThrowIfNull(accounts);

        Money writeOffAmount = invoice.RemainingAmount;
        invoice.WriteOff(reason);

        return _journalFactory.CreateWriteOffJournal(invoice, writeOffAmount, reason, accounts, postedAtUtc);
    }
}
