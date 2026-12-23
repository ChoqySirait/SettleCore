using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Reconciliation;

namespace SettleCore.Application.Abstractions;

public interface IReconciliationMatchRepository
{
    Task<ReconciliationMatch?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ReconciliationMatch>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<PagedResult<ReconciliationMatch>> GetPagedAsync(
        MatchStrategy? strategy,
        PaymentChannel? channel,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task AddAsync(ReconciliationMatch match, CancellationToken cancellationToken = default);
    Task AddRangeAsync(IEnumerable<ReconciliationMatch> matches, CancellationToken cancellationToken = default);
}
