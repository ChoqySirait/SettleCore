using Microsoft.EntityFrameworkCore;
using SettleCore.Application.Abstractions;
using SettleCore.Domain.Reconciliation;

namespace SettleCore.Infrastructure.Persistence.Repositories;

public sealed class ReconciliationMatchRepository : IReconciliationMatchRepository
{
    private readonly SettleCoreDbContext _dbContext;

    public ReconciliationMatchRepository(SettleCoreDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<ReconciliationMatch?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _dbContext.ReconciliationMatches.FirstOrDefaultAsync(m => m.Id == id, cancellationToken);

    public Task AddAsync(ReconciliationMatch match, CancellationToken cancellationToken = default) =>
        _dbContext.ReconciliationMatches.AddAsync(match, cancellationToken).AsTask();
}
