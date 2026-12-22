using Microsoft.EntityFrameworkCore;
using SettleCore.Application.Abstractions;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Reconciliation;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Infrastructure.Persistence.Repositories;

public sealed class StatementRepository : IStatementRepository
{
    private readonly SettleCoreDbContext _dbContext;

    public StatementRepository(SettleCoreDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<ExternalStatementLine?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _dbContext.ExternalStatementLines.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public async Task<IReadOnlySet<StatementFingerprint>> GetKnownFingerprintsAsync(CancellationToken cancellationToken = default)
    {
        List<StatementFingerprint> fingerprints = await _dbContext.ExternalStatementLines
            .AsNoTracking()
            .Select(s => s.Fingerprint)
            .ToListAsync(cancellationToken);

        return new HashSet<StatementFingerprint>(fingerprints);
    }

    public async Task<IReadOnlyList<ExternalStatementLine>> GetUnmatchedAsync(CancellationToken cancellationToken = default)
    {
        List<ExternalStatementLine> unmatched = await _dbContext.ExternalStatementLines
            .Where(s => s.MatchStatus == StatementMatchStatus.Unmatched)
            .OrderBy(s => s.ValueDate)
            .ToListAsync(cancellationToken);

        return unmatched.AsReadOnly();
    }

    public Task AddRangeAsync(IEnumerable<ExternalStatementLine> lines, CancellationToken cancellationToken = default) =>
        _dbContext.ExternalStatementLines.AddRangeAsync(lines, cancellationToken);

    public Task UpdateAsync(ExternalStatementLine line, CancellationToken cancellationToken = default)
    {
        if (_dbContext.Entry(line).State == EntityState.Detached)
        {
            _dbContext.ExternalStatementLines.Update(line);
        }

        return Task.CompletedTask;
    }
}
