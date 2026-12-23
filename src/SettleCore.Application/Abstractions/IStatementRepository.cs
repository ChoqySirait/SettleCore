using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Reconciliation;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Application.Abstractions;

public interface IStatementRepository
{
    Task<ExternalStatementLine?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlySet<StatementFingerprint>> GetKnownFingerprintsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ExternalStatementLine>> GetUnmatchedAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ExternalStatementLine>> GetDisputedAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ExternalStatementLine>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<PagedResult<ExternalStatementLine>> GetPagedAsync(
        StatementMatchStatus? matchStatus,
        PaymentChannel? channel,
        StatementDirection? direction,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task AddRangeAsync(IEnumerable<ExternalStatementLine> lines, CancellationToken cancellationToken = default);
    Task UpdateAsync(ExternalStatementLine line, CancellationToken cancellationToken = default);
}
