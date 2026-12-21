using SettleCore.Domain.Reconciliation;

namespace SettleCore.Application.Abstractions;

public interface IReconciliationMatchRepository
{
    Task<ReconciliationMatch?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(ReconciliationMatch match, CancellationToken cancellationToken = default);
}
