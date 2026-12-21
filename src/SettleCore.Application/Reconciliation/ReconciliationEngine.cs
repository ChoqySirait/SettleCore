using SettleCore.Application.Ledger;
using SettleCore.Application.Reconciliation.Models;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Ledger;
using SettleCore.Domain.Reconciliation;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Application.Reconciliation;

public sealed class ReconciliationEngine
{
    private readonly ReconciliationJournalFactory _journalFactory;

    public ReconciliationEngine(ReconciliationJournalFactory? journalFactory = null)
    {
        _journalFactory = journalFactory ?? new ReconciliationJournalFactory();
    }

    public ReconciliationRunResult Execute(ReconciliationRunRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ReconciliationOptions options = request.Options ?? ReconciliationOptions.Default;
        HashSet<StatementFingerprint> seenFingerprints = new(request.KnownFingerprints);

        List<ReconciliationMatch> matches = [];
        List<JournalEntry> generatedJournals = [];
        List<ExternalStatementLine> disputedStatements = [];
        List<ExternalStatementLine> ignoredStatements = [];
        List<string> warnings = [];
        int skippedDuplicateCount = 0;

        // Stage 0: Idempotency & Eligibility Filtering
        List<ExternalStatementLine> pendingStatements = [];
        foreach (ExternalStatementLine statement in request.IncomingStatements)
        {
            if (!seenFingerprints.Add(statement.Fingerprint))
            {
                skippedDuplicateCount++;
                continue;
            }

            if (statement.MatchStatus is StatementMatchStatus.Matched or StatementMatchStatus.Ignored)
            {
                continue;
            }

            if (statement.Direction == StatementDirection.Outflow)
            {
                statement.MarkIgnored("Outflow statement excluded from sales reconciliation.");
                ignoredStatements.Add(statement);
                continue;
            }

            if (statement.MatchStatus == StatementMatchStatus.Disputed)
            {
                disputedStatements.Add(statement);
                continue;
            }

            pendingStatements.Add(statement);
        }

        List<InternalInvoice> openInvoices = request.Invoices
            .Where(IsOpen)
            .ToList();

        foreach (ExternalStatementLine statement in pendingStatements)
        {
            // Stage 1: Exact Match (1-to-1)
            if (TryMatchExact(statement, openInvoices, options, request, matches, generatedJournals, disputedStatements, warnings))
            {
                continue;
            }

            // Stage 2: MDR / Fee Tolerance Match (1-to-1)
            if (TryMatchMdrTolerance(statement, openInvoices, options, request, matches, generatedJournals, disputedStatements, warnings))
            {
                continue;
            }

            // Stage 3: Unique Payment Code Variance Match (1-to-1)
            if (TryMatchUniqueCode(statement, openInvoices, options, request, matches, generatedJournals, disputedStatements, warnings))
            {
                continue;
            }

            // Stage 4: T+1 / T+N Batch Settlement Match (Many-to-One)
            if (TryMatchBatchSettlement(statement, openInvoices, options, request, matches, generatedJournals, disputedStatements, warnings))
            {
                continue;
            }

            // Stage 5: Reference-Linked Partial Payment & Dispute Flagging
            if (TryMatchPartialPayment(statement, openInvoices, options, request, matches, generatedJournals, disputedStatements, warnings))
            {
                continue;
            }

            statement.FlagAsDisputed("Unmatched statement: no invoice satisfied reconciliation rules.");
            disputedStatements.Add(statement);
        }

        return new ReconciliationRunResult(
            matches.AsReadOnly(),
            generatedJournals.AsReadOnly(),
            disputedStatements.AsReadOnly(),
            ignoredStatements.AsReadOnly(),
            skippedDuplicateCount,
            warnings.AsReadOnly());
    }

    private bool TryMatchExact(
        ExternalStatementLine statement,
        List<InternalInvoice> openInvoices,
        ReconciliationOptions options,
        ReconciliationRunRequest request,
        List<ReconciliationMatch> matches,
        List<JournalEntry> journals,
        List<ExternalStatementLine> disputedStatements,
        List<string> warnings)
    {
        List<InternalInvoice> candidates = openInvoices
            .Where(inv =>
                IsOpen(inv) &&
                inv.Channel == statement.Channel &&
                string.Equals(inv.GrossAmount.Currency, statement.Amount.Currency, StringComparison.Ordinal) &&
                IsWithinSettlementWindow(inv, statement, options.MaxSettlementWindowDays) &&
                statement.Amount == inv.RemainingAmount)
            .ToList();

        CandidateResolution resolution = ResolveCandidate(
            candidates,
            statement,
            "Ambiguous exact match: multiple invoices share identical amount and channel.");

        if (resolution.IsAmbiguous)
        {
            disputedStatements.Add(statement);
            warnings.Add(resolution.Warning!);
            return true;
        }

        if (resolution.Invoice is null)
        {
            return false;
        }

        InternalInvoice invoice = resolution.Invoice;
        invoice.ApplySettlement(statement.Amount);
        statement.MarkMatched();

        var match = ReconciliationMatch.Create(
            statement.Id,
            [invoice.Id],
            MatchStrategy.Exact,
            statement.Amount,
            statement.Amount,
            request.RunAtUtc);

        AttachJournal(match, request.Accounts, request.RunAtUtc, matches, journals);
        return true;
    }

    private bool TryMatchMdrTolerance(
        ExternalStatementLine statement,
        List<InternalInvoice> openInvoices,
        ReconciliationOptions options,
        ReconciliationRunRequest request,
        List<ReconciliationMatch> matches,
        List<JournalEntry> journals,
        List<ExternalStatementLine> disputedStatements,
        List<string> warnings)
    {
        decimal mdrRate = options.GetMdrRate(statement.Channel);
        if (mdrRate <= 0m)
        {
            return false;
        }

        List<InternalInvoice> candidates = openInvoices
            .Where(inv =>
            {
                if (!IsOpen(inv) ||
                    inv.Channel != statement.Channel ||
                    !string.Equals(inv.GrossAmount.Currency, statement.Amount.Currency, StringComparison.Ordinal) ||
                    !IsWithinSettlementWindow(inv, statement, options.MaxSettlementWindowDays))
                {
                    return false;
                }

                Money expectedFee = inv.RemainingAmount.CalculateFee(mdrRate);
                Money expectedNet = inv.RemainingAmount - expectedFee;
                return (statement.Amount - expectedNet).Abs().Amount <= options.MdrRoundingTolerance;
            })
            .ToList();

        CandidateResolution resolution = ResolveCandidate(
            candidates,
            statement,
            "Ambiguous MDR tolerance match: multiple invoices match net settlement amount.");

        if (resolution.IsAmbiguous)
        {
            disputedStatements.Add(statement);
            warnings.Add(resolution.Warning!);
            return true;
        }

        if (resolution.Invoice is null)
        {
            return false;
        }

        InternalInvoice invoice = resolution.Invoice;
        Money expectedGross = invoice.RemainingAmount;
        invoice.MarkMatchedWithVariance(statement.Amount, $"MDR {mdrRate:P2} deduction");
        statement.MarkMatched();

        var match = ReconciliationMatch.Create(
            statement.Id,
            [invoice.Id],
            MatchStrategy.MdrTolerance,
            expectedGross,
            statement.Amount,
            request.RunAtUtc);

        AttachJournal(match, request.Accounts, request.RunAtUtc, matches, journals);
        return true;
    }

    private bool TryMatchUniqueCode(
        ExternalStatementLine statement,
        List<InternalInvoice> openInvoices,
        ReconciliationOptions options,
        ReconciliationRunRequest request,
        List<ReconciliationMatch> matches,
        List<JournalEntry> journals,
        List<ExternalStatementLine> disputedStatements,
        List<string> warnings)
    {
        if (!options.UniqueCodeEligibleChannels.Contains(statement.Channel))
        {
            return false;
        }

        List<InternalInvoice> candidates = openInvoices
            .Where(inv =>
            {
                if (!IsOpen(inv) ||
                    inv.Channel != statement.Channel ||
                    !string.Equals(inv.GrossAmount.Currency, statement.Amount.Currency, StringComparison.Ordinal) ||
                    !IsWithinSettlementWindow(inv, statement, options.MaxSettlementWindowDays))
                {
                    return false;
                }

                Money diff = statement.Amount - inv.RemainingAmount;
                return diff.Amount > 0m && diff.Amount <= options.MaxUniqueCodeVariance;
            })
            .ToList();

        CandidateResolution resolution = ResolveCandidate(
            candidates,
            statement,
            "Ambiguous unique code match: multiple invoices fall within unique code variance.");

        if (resolution.IsAmbiguous)
        {
            disputedStatements.Add(statement);
            warnings.Add(resolution.Warning!);
            return true;
        }

        if (resolution.Invoice is null)
        {
            return false;
        }

        InternalInvoice invoice = resolution.Invoice;
        Money expectedGross = invoice.RemainingAmount;
        Money variance = statement.Amount - expectedGross;
        invoice.MarkMatchedWithVariance(statement.Amount, $"Unique payment code variance (+{variance})");
        statement.MarkMatched();

        var match = ReconciliationMatch.Create(
            statement.Id,
            [invoice.Id],
            MatchStrategy.UniqueCodeVariance,
            expectedGross,
            statement.Amount,
            request.RunAtUtc);

        AttachJournal(match, request.Accounts, request.RunAtUtc, matches, journals);
        return true;
    }

    private bool TryMatchBatchSettlement(
        ExternalStatementLine statement,
        List<InternalInvoice> openInvoices,
        ReconciliationOptions options,
        ReconciliationRunRequest request,
        List<ReconciliationMatch> matches,
        List<JournalEntry> journals,
        List<ExternalStatementLine> disputedStatements,
        List<string> warnings)
    {
        if (!options.BatchEligibleChannels.Contains(statement.Channel))
        {
            return false;
        }

        decimal mdrRate = options.GetMdrRate(statement.Channel);
        DateOnly minIssueDate = statement.ValueDate.AddDays(-options.BatchSettlementLookbackDays);

        var candidateGroups = openInvoices
            .Where(inv =>
                IsOpen(inv) &&
                inv.Channel == statement.Channel &&
                string.Equals(inv.GrossAmount.Currency, statement.Amount.Currency, StringComparison.Ordinal))
            .Select(inv => (Invoice: inv, IssueDate: DateOnly.FromDateTime(inv.IssuedAtUtc.UtcDateTime)))
            .Where(x => x.IssueDate >= minIssueDate && x.IssueDate <= statement.ValueDate)
            .GroupBy(x => x.IssueDate)
            .Select(g => g.Select(x => x.Invoice).ToList())
            .Where(group => group.Count >= 2)
            .Where(group =>
            {
                Money batchGross = SumRemaining(group, statement.Amount.Currency);
                Money expectedBatchNet = SumExpectedNet(group, mdrRate, statement.Amount.Currency);
                return statement.Amount == batchGross ||
                       (statement.Amount - expectedBatchNet).Abs().Amount <= (options.MdrRoundingTolerance * group.Count);
            })
            .ToList();

        if (candidateGroups.Count == 0)
        {
            return false;
        }

        if (candidateGroups.Count > 1)
        {
            const string reason = "Ambiguous batch settlement: multiple invoice date-groups match statement amount.";
            statement.FlagAsDisputed(reason);
            disputedStatements.Add(statement);
            warnings.Add($"Statement '{statement.ExternalReference}': {reason}");
            return true;
        }

        List<InternalInvoice> batch = candidateGroups[0];
        Money batchGrossTotal = SumRemaining(batch, statement.Amount.Currency);
        bool isExactBatch = statement.Amount == batchGrossTotal;

        foreach (InternalInvoice invoice in batch)
        {
            if (isExactBatch)
            {
                invoice.ApplySettlement(invoice.RemainingAmount);
            }
            else
            {
                Money expectedFee = invoice.RemainingAmount.CalculateFee(mdrRate);
                Money expectedNet = invoice.RemainingAmount - expectedFee;
                invoice.MarkMatchedWithVariance(expectedNet, $"Batch settlement ({statement.ExternalReference})");
            }
        }

        statement.MarkMatched();

        var match = ReconciliationMatch.Create(
            statement.Id,
            batch.Select(i => i.Id),
            MatchStrategy.BatchSettlement,
            batchGrossTotal,
            statement.Amount,
            request.RunAtUtc,
            $"Batch of {batch.Count} invoices");

        AttachJournal(match, request.Accounts, request.RunAtUtc, matches, journals);
        return true;
    }

    private bool TryMatchPartialPayment(
        ExternalStatementLine statement,
        List<InternalInvoice> openInvoices,
        ReconciliationOptions options,
        ReconciliationRunRequest request,
        List<ReconciliationMatch> matches,
        List<JournalEntry> journals,
        List<ExternalStatementLine> disputedStatements,
        List<string> warnings)
    {
        List<InternalInvoice> candidates = openInvoices
            .Where(inv =>
                IsOpen(inv) &&
                inv.Channel == statement.Channel &&
                string.Equals(inv.GrossAmount.Currency, statement.Amount.Currency, StringComparison.Ordinal) &&
                IsWithinSettlementWindow(inv, statement, options.MaxSettlementWindowDays) &&
                statement.Amount < inv.RemainingAmount &&
                statement.ExternalReference.Contains(inv.InvoiceNumber, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (candidates.Count == 0)
        {
            return false;
        }

        if (candidates.Count > 1)
        {
            const string reason = "Ambiguous partial payment: multiple invoices match external reference.";
            statement.FlagAsDisputed(reason);
            disputedStatements.Add(statement);
            warnings.Add($"Statement '{statement.ExternalReference}': {reason}");
            return true;
        }

        InternalInvoice invoice = candidates[0];
        Money remainingBefore = invoice.RemainingAmount;
        invoice.ApplySettlement(statement.Amount);
        statement.MarkMatched();

        var match = ReconciliationMatch.Create(
            statement.Id,
            [invoice.Id],
            MatchStrategy.PartialSettlement,
            remainingBefore,
            statement.Amount,
            request.RunAtUtc,
            "Reference-linked partial settlement");

        AttachJournal(match, request.Accounts, request.RunAtUtc, matches, journals);
        return true;
    }

    private void AttachJournal(
        ReconciliationMatch match,
        ChartOfAccountsMap accounts,
        DateTimeOffset postedAtUtc,
        List<ReconciliationMatch> matches,
        List<JournalEntry> journals)
    {
        JournalEntry journal = _journalFactory.CreateSettlementJournal(match, accounts, postedAtUtc);
        match.AttachJournalEntry(journal.Id);
        matches.Add(match);
        journals.Add(journal);
    }

    private static CandidateResolution ResolveCandidate(
        List<InternalInvoice> candidates,
        ExternalStatementLine statement,
        string ambiguityReason)
    {
        if (candidates.Count == 0)
        {
            return CandidateResolution.None;
        }

        if (candidates.Count == 1)
        {
            return CandidateResolution.Single(candidates[0]);
        }

        List<InternalInvoice> refMatches = candidates
            .Where(inv => statement.ExternalReference.Contains(inv.InvoiceNumber, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (refMatches.Count == 1)
        {
            return CandidateResolution.Single(refMatches[0]);
        }

        statement.FlagAsDisputed(ambiguityReason);
        return CandidateResolution.Ambiguous($"Statement '{statement.ExternalReference}': {ambiguityReason}");
    }

    private static bool IsOpen(InternalInvoice invoice) =>
        invoice.Status is InvoiceStatus.Unmatched or InvoiceStatus.PartiallySettled;

    private static bool IsWithinSettlementWindow(
        InternalInvoice invoice,
        ExternalStatementLine statement,
        int maxSettlementWindowDays)
    {
        DateOnly invoiceDate = DateOnly.FromDateTime(invoice.IssuedAtUtc.UtcDateTime);
        int dayDiff = statement.ValueDate.DayNumber - invoiceDate.DayNumber;
        return dayDiff >= 0 && dayDiff <= maxSettlementWindowDays;
    }

    private static Money SumRemaining(IEnumerable<InternalInvoice> invoices, string currency)
    {
        Money total = Money.Zero(currency);
        foreach (InternalInvoice invoice in invoices)
        {
            total += invoice.RemainingAmount;
        }

        return total;
    }

    private static Money SumExpectedNet(IEnumerable<InternalInvoice> invoices, decimal mdrRate, string currency)
    {
        Money total = Money.Zero(currency);
        foreach (InternalInvoice invoice in invoices)
        {
            Money fee = invoice.RemainingAmount.CalculateFee(mdrRate);
            total += invoice.RemainingAmount - fee;
        }

        return total;
    }

    private readonly record struct CandidateResolution(InternalInvoice? Invoice, bool IsAmbiguous, string? Warning)
    {
        public static CandidateResolution None => new(null, false, null);
        public static CandidateResolution Single(InternalInvoice invoice) => new(invoice, false, null);
        public static CandidateResolution Ambiguous(string warning) => new(null, true, warning);
    }
}
