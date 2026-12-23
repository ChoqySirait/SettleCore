using SettleCore.Application.Abstractions;
using SettleCore.Application.DTOs;
using SettleCore.Application.Reconciliation;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Ledger;

namespace SettleCore.Application.UseCases;

public sealed class LedgerQueryService
{
    private readonly ILedgerRepository _ledgerRepository;
    private readonly IChartOfAccountsProvider _coaProvider;
    private readonly IUnitOfWork _unitOfWork;
    private readonly DisputeResolutionService _disputeService;

    public LedgerQueryService(
        ILedgerRepository ledgerRepository,
        IChartOfAccountsProvider coaProvider,
        IUnitOfWork unitOfWork,
        DisputeResolutionService disputeService)
    {
        _ledgerRepository = ledgerRepository;
        _coaProvider = coaProvider;
        _unitOfWork = unitOfWork;
        _disputeService = disputeService;
    }

    public async Task<IReadOnlyList<AccountBalanceDto>> GetAccountsWithBalancesAsync(
        CancellationToken cancellationToken = default)
    {
        await _coaProvider.EnsureDefaultChartOfAccountsAsync(cancellationToken);
        IReadOnlyList<Account> accounts = await _ledgerRepository.GetAllAccountsAsync(cancellationToken);
        IReadOnlyList<JournalEntry> entries = await _ledgerRepository.GetAllJournalEntriesWithLinesAsync(cancellationToken);

        Dictionary<Guid, (decimal Debits, decimal Credits)> totalsByAccount = new();
        foreach (JournalLine line in entries.SelectMany(e => e.Lines))
        {
            totalsByAccount.TryGetValue(line.AccountId, out (decimal Debits, decimal Credits) current);
            totalsByAccount[line.AccountId] = line.Side == EntrySide.Debit
                ? (current.Debits + line.Amount.Amount, current.Credits)
                : (current.Debits, current.Credits + line.Amount.Amount);
        }

        return accounts
            .OrderBy(a => a.Code, StringComparer.Ordinal)
            .Select(account =>
            {
                totalsByAccount.TryGetValue(account.Id, out (decimal Debits, decimal Credits) totals);
                decimal netBalance = account.NormalBalance == EntrySide.Debit
                    ? totals.Debits - totals.Credits
                    : totals.Credits - totals.Debits;

                return new AccountBalanceDto(
                    account.Id,
                    account.Code,
                    account.Name,
                    account.Type,
                    account.NormalBalance,
                    account.Currency,
                    account.IsActive,
                    totals.Debits,
                    totals.Credits,
                    netBalance);
            })
            .ToArray()
            .AsReadOnly();
    }

    public async Task<PagedResult<JournalEntryDto>> GetJournalEntriesAsync(
        int page,
        int pageSize,
        string? referenceSearch,
        bool? onlyReversals,
        CancellationToken cancellationToken = default)
    {
        int validPage = Math.Max(1, page);
        int validPageSize = Math.Clamp(pageSize, 1, 100);

        PagedResult<JournalEntry> paged = await _ledgerRepository.GetPagedJournalEntriesAsync(
            referenceSearch,
            onlyReversals,
            validPage,
            validPageSize,
            cancellationToken);

        return new PagedResult<JournalEntryDto>(
            paged.Items.Select(e => e.ToDto()).ToArray().AsReadOnly(),
            paged.Page,
            paged.PageSize,
            paged.TotalCount);
    }

    public async Task<JournalEntryDto> ReverseJournalEntryAsync(
        Guid entryId,
        ReverseJournalRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        JournalEntry original = await _ledgerRepository.GetByIdAsync(entryId, cancellationToken)
            ?? throw new KeyNotFoundException($"Journal entry '{entryId}' was not found.");

        JournalEntry reversal = _disputeService.ReversePostedJournal(
            original,
            request.Reason,
            DateTimeOffset.UtcNow);

        await _ledgerRepository.AddJournalEntryAsync(reversal, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return reversal.ToDto();
    }

    public async Task<TrialBalanceDto> GetTrialBalanceAsync(
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<AccountBalanceDto> accounts = await GetAccountsWithBalancesAsync(cancellationToken);

        decimal grandTotalDebits = accounts.Sum(a => a.TotalDebits);
        decimal grandTotalCredits = accounts.Sum(a => a.TotalCredits);
        string currency = accounts.Count > 0 ? accounts[0].Currency : "IDR";

        return new TrialBalanceDto(
            DateTimeOffset.UtcNow,
            currency,
            accounts,
            grandTotalDebits,
            grandTotalCredits,
            grandTotalDebits == grandTotalCredits);
    }
}
