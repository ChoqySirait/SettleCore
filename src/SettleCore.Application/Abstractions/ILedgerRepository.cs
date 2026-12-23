using SettleCore.Domain.Ledger;

namespace SettleCore.Application.Abstractions;

public interface ILedgerRepository
{
    Task<JournalEntry?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Account?> GetAccountByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Account>> GetAllAccountsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<JournalEntry>> GetAllJournalEntriesWithLinesAsync(CancellationToken cancellationToken = default);
    Task<PagedResult<JournalEntry>> GetPagedJournalEntriesAsync(
        string? referenceSearch,
        bool? onlyReversals,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task AddJournalEntryAsync(JournalEntry entry, CancellationToken cancellationToken = default);
    Task AddJournalEntriesAsync(IEnumerable<JournalEntry> entries, CancellationToken cancellationToken = default);
}
