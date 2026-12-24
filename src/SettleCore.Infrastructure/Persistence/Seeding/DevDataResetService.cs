using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SettleCore.Application.Abstractions;

namespace SettleCore.Infrastructure.Persistence.Seeding;

public sealed class DevDataResetService : IDevDataResetService
{
    private readonly SettleCoreDbContext _dbContext;

    public DevDataResetService(SettleCoreDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task ResetTransactionalDataAsync(CancellationToken cancellationToken = default)
    {
        await using IDbContextTransaction transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        // Delete strictly in FK-safe order while preserving the seeded Chart of Accounts.
        await _dbContext.ReconciliationMatches.ExecuteDeleteAsync(cancellationToken);
        await _dbContext.JournalLines.ExecuteDeleteAsync(cancellationToken);
        await _dbContext.JournalEntries
            .Where(j => j.ReversesEntryId != null)
            .ExecuteDeleteAsync(cancellationToken);
        await _dbContext.JournalEntries.ExecuteDeleteAsync(cancellationToken);
        await _dbContext.ExternalStatementLines.ExecuteDeleteAsync(cancellationToken);
        await _dbContext.InternalInvoices.ExecuteDeleteAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }
}
