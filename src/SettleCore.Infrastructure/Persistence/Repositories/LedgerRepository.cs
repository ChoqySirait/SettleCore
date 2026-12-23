using Microsoft.EntityFrameworkCore;
using SettleCore.Application.Abstractions;
using SettleCore.Domain.Ledger;

namespace SettleCore.Infrastructure.Persistence.Repositories;

public sealed class LedgerRepository : ILedgerRepository
{
    private readonly SettleCoreDbContext _dbContext;

    public LedgerRepository(SettleCoreDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<JournalEntry?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _dbContext.JournalEntries
            .Include(j => j.Lines)
            .FirstOrDefaultAsync(j => j.Id == id, cancellationToken);

    public Task<Account?> GetAccountByCodeAsync(string code, CancellationToken cancellationToken = default) =>
        _dbContext.Accounts.FirstOrDefaultAsync(a => a.Code == code, cancellationToken);

    public async Task<IReadOnlyList<Account>> GetAllAccountsAsync(CancellationToken cancellationToken = default)
    {
        List<Account> accounts = await _dbContext.Accounts
            .AsNoTracking()
            .OrderBy(a => a.Code)
            .ToListAsync(cancellationToken);

        return accounts.AsReadOnly();
    }

    public async Task<IReadOnlyList<JournalEntry>> GetAllJournalEntriesWithLinesAsync(CancellationToken cancellationToken = default)
    {
        List<JournalEntry> entries = await _dbContext.JournalEntries
            .AsNoTracking()
            .Include(j => j.Lines)
            .ToListAsync(cancellationToken);

        return entries.OrderByDescending(e => e.PostedAtUtc).ToArray().AsReadOnly();
    }

    public async Task<PagedResult<JournalEntry>> GetPagedJournalEntriesAsync(
        string? referenceSearch,
        bool? onlyReversals,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        IQueryable<JournalEntry> query = _dbContext.JournalEntries
            .AsNoTracking()
            .Include(j => j.Lines);

        if (!string.IsNullOrWhiteSpace(referenceSearch))
        {
            string term = referenceSearch.Trim().ToLowerInvariant();
            query = query.Where(j =>
                j.ReferenceCode.ToLower().Contains(term) ||
                j.Description.ToLower().Contains(term));
        }

        if (onlyReversals.HasValue)
        {
            query = onlyReversals.Value
                ? query.Where(j => j.ReversesEntryId != null)
                : query.Where(j => j.ReversesEntryId == null);
        }

        List<JournalEntry> filtered = await query.ToListAsync(cancellationToken);
        List<JournalEntry> ordered = filtered
            .OrderByDescending(j => j.PostedAtUtc)
            .ThenBy(j => j.ReferenceCode, StringComparer.Ordinal)
            .ToList();

        IReadOnlyList<JournalEntry> pageItems = ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToArray()
            .AsReadOnly();

        return new PagedResult<JournalEntry>(pageItems, page, pageSize, ordered.Count);
    }

    public Task AddJournalEntryAsync(JournalEntry entry, CancellationToken cancellationToken = default) =>
        _dbContext.JournalEntries.AddAsync(entry, cancellationToken).AsTask();

    public Task AddJournalEntriesAsync(IEnumerable<JournalEntry> entries, CancellationToken cancellationToken = default) =>
        _dbContext.JournalEntries.AddRangeAsync(entries, cancellationToken);
}
