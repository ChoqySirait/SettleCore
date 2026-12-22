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

    public Task AddJournalEntryAsync(JournalEntry entry, CancellationToken cancellationToken = default) =>
        _dbContext.JournalEntries.AddAsync(entry, cancellationToken).AsTask();
}
