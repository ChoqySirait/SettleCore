using SettleCore.Application.Abstractions;
using SettleCore.Application.DTOs;
using SettleCore.Application.Reconciliation;
using SettleCore.Application.Reconciliation.Models;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Ledger;
using SettleCore.Domain.Reconciliation;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Application.UseCases;

public sealed class ReconciliationOrchestrator
{
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly IStatementRepository _statementRepository;
    private readonly ILedgerRepository _ledgerRepository;
    private readonly IReconciliationMatchRepository _matchRepository;
    private readonly IChartOfAccountsProvider _coaProvider;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ReconciliationEngine _engine;
    private readonly DisputeResolutionService _disputeService;

    public ReconciliationOrchestrator(
        IInvoiceRepository invoiceRepository,
        IStatementRepository statementRepository,
        ILedgerRepository ledgerRepository,
        IReconciliationMatchRepository matchRepository,
        IChartOfAccountsProvider coaProvider,
        IUnitOfWork unitOfWork,
        ReconciliationEngine engine,
        DisputeResolutionService disputeService)
    {
        _invoiceRepository = invoiceRepository;
        _statementRepository = statementRepository;
        _ledgerRepository = ledgerRepository;
        _matchRepository = matchRepository;
        _coaProvider = coaProvider;
        _unitOfWork = unitOfWork;
        _engine = engine;
        _disputeService = disputeService;
    }

    public async Task<ReconciliationExecutionSummaryDto> RunReconciliationAsync(
        ReconciliationRunOptionsDto? overrides = null,
        CancellationToken cancellationToken = default)
    {
        ChartOfAccountsMap accounts = await _coaProvider.EnsureDefaultChartOfAccountsAsync(cancellationToken);
        IReadOnlyList<InternalInvoice> openInvoices = await _invoiceRepository.GetOpenInvoicesAsync(cancellationToken);
        IReadOnlyList<ExternalStatementLine> unmatchedStatements = await _statementRepository.GetUnmatchedAsync(cancellationToken);
        IReadOnlySet<StatementFingerprint> allKnownFingerprints = await _statementRepository.GetKnownFingerprintsAsync(cancellationToken);

        // Exclude the fingerprints of the pending unmatched statements themselves so Stage 0
        // does not treat already-persisted pending rows as duplicates.
        var historicalFingerprints = new HashSet<StatementFingerprint>(allKnownFingerprints);
        foreach (ExternalStatementLine pending in unmatchedStatements)
        {
            historicalFingerprints.Remove(pending.Fingerprint);
        }

        ReconciliationOptions options = overrides is null
            ? ReconciliationOptions.Default
            : ReconciliationOptions.Create(
                mdrRoundingTolerance: overrides.MdrRoundingTolerance ?? ReconciliationOptions.Default.MdrRoundingTolerance,
                maxUniqueCodeVariance: overrides.MaxUniqueCodeVariance ?? ReconciliationOptions.Default.MaxUniqueCodeVariance,
                maxSettlementWindowDays: overrides.MaxSettlementWindowDays ?? ReconciliationOptions.Default.MaxSettlementWindowDays,
                batchSettlementLookbackDays: overrides.BatchSettlementLookbackDays ?? ReconciliationOptions.Default.BatchSettlementLookbackDays);

        DateTimeOffset runAtUtc = DateTimeOffset.UtcNow;
        ReconciliationRunResult result = _engine.Execute(new ReconciliationRunRequest(
            openInvoices,
            unmatchedStatements,
            historicalFingerprints,
            accounts,
            runAtUtc,
            options));

        foreach (InternalInvoice invoice in openInvoices)
        {
            await _invoiceRepository.UpdateAsync(invoice, cancellationToken);
        }

        foreach (ExternalStatementLine statement in unmatchedStatements)
        {
            await _statementRepository.UpdateAsync(statement, cancellationToken);
        }

        if (result.GeneratedJournalEntries.Count > 0)
        {
            await _ledgerRepository.AddJournalEntriesAsync(result.GeneratedJournalEntries, cancellationToken);
        }

        if (result.Matches.Count > 0)
        {
            await _matchRepository.AddRangeAsync(result.Matches, cancellationToken);
        }

        if (unmatchedStatements.Count > 0 || result.Matches.Count > 0 || result.GeneratedJournalEntries.Count > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        Dictionary<MatchStrategy, int> byStrategy = Enum.GetValues<MatchStrategy>()
            .ToDictionary(s => s, s => result.Matches.Count(m => m.Strategy == s));

        decimal totalGross = result.Matches.Sum(m => m.ExpectedGrossTotal.Amount);
        decimal totalSettled = result.Matches.Sum(m => m.ActualSettledAmount.Amount);
        decimal totalMdr = result.Matches.Where(m => m.VarianceAmount.IsNegative).Sum(m => m.VarianceAmount.Abs().Amount);
        decimal totalVarianceIncome = result.Matches.Where(m => m.VarianceAmount.IsPositive).Sum(m => m.VarianceAmount.Amount);

        return new ReconciliationExecutionSummaryDto(
            unmatchedStatements.Count,
            result.Matches.Count,
            byStrategy.AsReadOnly(),
            result.DisputedStatements.Count,
            result.IgnoredStatements.Count,
            result.SkippedDuplicateStatementCount,
            result.GeneratedJournalEntries.Count,
            totalGross,
            totalSettled,
            totalMdr,
            totalVarianceIncome,
            "IDR",
            result.Warnings);
    }

    public async Task<ReconciliationDashboardSummaryDto> GetSummaryAsync(
        CancellationToken cancellationToken = default)
    {
        ChartOfAccountsMap accounts = await _coaProvider.EnsureDefaultChartOfAccountsAsync(cancellationToken);
        IReadOnlyList<InternalInvoice> invoices = await _invoiceRepository.GetAllAsync(cancellationToken);
        IReadOnlyList<ExternalStatementLine> statements = await _statementRepository.GetAllAsync(cancellationToken);
        IReadOnlyList<JournalEntry> entries = await _ledgerRepository.GetAllJournalEntriesWithLinesAsync(cancellationToken);

        Dictionary<InvoiceStatus, int> invoicesByStatus = Enum.GetValues<InvoiceStatus>()
            .ToDictionary(s => s, s => invoices.Count(i => i.Status == s));

        Dictionary<StatementMatchStatus, int> statementsByStatus = Enum.GetValues<StatementMatchStatus>()
            .ToDictionary(s => s, s => statements.Count(st => st.MatchStatus == s));

        int inflowCount = statements.Count(s => s.Direction == StatementDirection.Inflow);
        int matchedInflowCount = statements.Count(s =>
            s.Direction == StatementDirection.Inflow && s.MatchStatus == StatementMatchStatus.Matched);

        decimal autoMatchRate = inflowCount == 0
            ? 0m
            : Math.Round(matchedInflowCount * 100m / inflowCount, 2, MidpointRounding.ToEven);

        decimal cashNet = 0m;
        decimal mdrNet = 0m;
        decimal varianceIncomeNet = 0m;
        decimal grandDebits = 0m;
        decimal grandCredits = 0m;

        foreach (JournalLine line in entries.SelectMany(e => e.Lines))
        {
            if (line.Side == EntrySide.Debit)
            {
                grandDebits += line.Amount.Amount;
                if (line.AccountId == accounts.CashBankAccountId) cashNet += line.Amount.Amount;
                if (line.AccountId == accounts.MdrExpenseAccountId) mdrNet += line.Amount.Amount;
                if (line.AccountId == accounts.VarianceIncomeAccountId) varianceIncomeNet -= line.Amount.Amount;
            }
            else
            {
                grandCredits += line.Amount.Amount;
                if (line.AccountId == accounts.CashBankAccountId) cashNet -= line.Amount.Amount;
                if (line.AccountId == accounts.MdrExpenseAccountId) mdrNet -= line.Amount.Amount;
                if (line.AccountId == accounts.VarianceIncomeAccountId) varianceIncomeNet += line.Amount.Amount;
            }
        }

        return new ReconciliationDashboardSummaryDto(
            invoices.Count,
            invoicesByStatus.AsReadOnly(),
            invoices.Sum(i => i.GrossAmount.Amount),
            invoices.Sum(i => i.SettledAmount.Amount),
            statements.Count,
            statementsByStatus.AsReadOnly(),
            statementsByStatus[StatementMatchStatus.Disputed],
            autoMatchRate,
            cashNet,
            mdrNet,
            varianceIncomeNet,
            grandDebits == grandCredits,
            "IDR");
    }

    public async Task<IReadOnlyList<DisputeQueueItemDto>> GetDisputeQueueAsync(
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ExternalStatementLine> disputed = await _statementRepository.GetDisputedAsync(cancellationToken);
        IReadOnlyList<InternalInvoice> openInvoices = await _invoiceRepository.GetOpenInvoicesAsync(cancellationToken);

        List<DisputeQueueItemDto> queue = [];
        foreach (ExternalStatementLine stmt in disputed)
        {
            IReadOnlyList<DisputeCandidateInvoiceDto> candidates = openInvoices
                .Where(inv =>
                    inv.Channel == stmt.Channel &&
                    string.Equals(inv.GrossAmount.Currency, stmt.Amount.Currency, StringComparison.Ordinal) &&
                    Math.Abs(stmt.ValueDate.DayNumber - DateOnly.FromDateTime(inv.IssuedAtUtc.UtcDateTime).DayNumber) <= 7)
                .Select(inv =>
                {
                    decimal variance = stmt.Amount.Amount - inv.RemainingAmount.Amount;
                    return new DisputeCandidateInvoiceDto(
                        inv.Id,
                        inv.InvoiceNumber,
                        inv.Channel,
                        inv.RemainingAmount.Amount,
                        inv.RemainingAmount.Currency,
                        inv.IssuedAtUtc,
                        variance,
                        Math.Abs(variance));
                })
                .OrderBy(c => c.AbsoluteVariance)
                .Take(10)
                .ToArray()
                .AsReadOnly();

            queue.Add(new DisputeQueueItemDto(stmt.ToDto(), candidates));
        }

        return queue.AsReadOnly();
    }

    public async Task<ReconciliationMatchDto> ResolveDisputeAsync(
        Guid statementLineId,
        ResolveDisputeRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ExternalStatementLine statement = await _statementRepository.GetByIdAsync(statementLineId, cancellationToken)
            ?? throw new KeyNotFoundException($"Statement line '{statementLineId}' was not found.");

        if (request.InvoiceIds is null || request.InvoiceIds.Count == 0)
        {
            throw new ArgumentException("At least one invoice ID must be provided.", nameof(request));
        }

        IReadOnlyList<InternalInvoice> invoices = await _invoiceRepository.GetByIdsAsync(request.InvoiceIds, cancellationToken);
        if (invoices.Count != request.InvoiceIds.Distinct().Count())
        {
            throw new KeyNotFoundException("One or more specified invoices were not found.");
        }

        ChartOfAccountsMap accounts = await _coaProvider.EnsureDefaultChartOfAccountsAsync(cancellationToken);
        (ReconciliationMatch match, JournalEntry journal) = _disputeService.ResolveManuallyWithVariance(
            statement,
            invoices,
            request.AuditReason,
            accounts,
            DateTimeOffset.UtcNow,
            request.ShortfallAccountCode);

        await _statementRepository.UpdateAsync(statement, cancellationToken);
        foreach (InternalInvoice invoice in invoices)
        {
            await _invoiceRepository.UpdateAsync(invoice, cancellationToken);
        }

        await _ledgerRepository.AddJournalEntryAsync(journal, cancellationToken);
        await _matchRepository.AddAsync(match, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return match.ToDto();
    }

    public async Task<JournalEntryDto> WriteOffInvoiceAsync(
        Guid invoiceId,
        WriteOffInvoiceRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        InternalInvoice invoice = await _invoiceRepository.GetByIdAsync(invoiceId, cancellationToken)
            ?? throw new KeyNotFoundException($"Invoice '{invoiceId}' was not found.");

        ChartOfAccountsMap accounts = await _coaProvider.EnsureDefaultChartOfAccountsAsync(cancellationToken);
        JournalEntry journal = _disputeService.WriteOffInvoice(
            invoice,
            request.Reason,
            accounts,
            DateTimeOffset.UtcNow);

        await _invoiceRepository.UpdateAsync(invoice, cancellationToken);
        await _ledgerRepository.AddJournalEntryAsync(journal, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return journal.ToDto();
    }

    public async Task<PagedResult<InternalInvoiceDto>> GetInvoicesPagedAsync(
        InvoiceStatus? status,
        PaymentChannel? channel,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        (int validPage, int validPageSize) = NormalizePagination(page, pageSize);
        PagedResult<InternalInvoice> paged = await _invoiceRepository.GetPagedAsync(
            status, channel, search, validPage, validPageSize, cancellationToken);

        return new PagedResult<InternalInvoiceDto>(
            paged.Items.Select(i => i.ToDto()).ToArray().AsReadOnly(),
            paged.Page,
            paged.PageSize,
            paged.TotalCount);
    }

    public async Task<PagedResult<ExternalStatementLineDto>> GetStatementsPagedAsync(
        StatementMatchStatus? matchStatus,
        PaymentChannel? channel,
        StatementDirection? direction,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        (int validPage, int validPageSize) = NormalizePagination(page, pageSize);
        PagedResult<ExternalStatementLine> paged = await _statementRepository.GetPagedAsync(
            matchStatus, channel, direction, validPage, validPageSize, cancellationToken);

        return new PagedResult<ExternalStatementLineDto>(
            paged.Items.Select(s => s.ToDto()).ToArray().AsReadOnly(),
            paged.Page,
            paged.PageSize,
            paged.TotalCount);
    }

    public async Task<PagedResult<ReconciliationMatchDto>> GetMatchesPagedAsync(
        MatchStrategy? strategy,
        PaymentChannel? channel,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        (int validPage, int validPageSize) = NormalizePagination(page, pageSize);
        PagedResult<ReconciliationMatch> paged = await _matchRepository.GetPagedAsync(
            strategy, channel, validPage, validPageSize, cancellationToken);

        return new PagedResult<ReconciliationMatchDto>(
            paged.Items.Select(m => m.ToDto()).ToArray().AsReadOnly(),
            paged.Page,
            paged.PageSize,
            paged.TotalCount);
    }

    private static (int Page, int PageSize) NormalizePagination(int page, int pageSize) =>
        (Math.Max(1, page), Math.Clamp(pageSize, 1, 100));
}
