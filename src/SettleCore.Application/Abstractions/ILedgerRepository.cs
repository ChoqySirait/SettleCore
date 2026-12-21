using SettleCore.Domain.Ledger;

namespace SettleCore.Application.Abstractions;

public interface ILedgerRepository
{
    Task<JournalEntry?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Account?> GetAccountByCodeAsync(string code, CancellationToken cancellationToken = default);
    Task AddJournalEntryAsync(JournalEntry entry, CancellationToken cancellationToken = default);
}
