using SettleCore.Domain.Reconciliation;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Application.Abstractions;

public interface IStatementRepository
{
    Task<ExternalStatementLine?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlySet<StatementFingerprint>> GetKnownFingerprintsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ExternalStatementLine>> GetUnmatchedAsync(CancellationToken cancellationToken = default);
    Task AddRangeAsync(IEnumerable<ExternalStatementLine> lines, CancellationToken cancellationToken = default);
    Task UpdateAsync(ExternalStatementLine line, CancellationToken cancellationToken = default);
}
