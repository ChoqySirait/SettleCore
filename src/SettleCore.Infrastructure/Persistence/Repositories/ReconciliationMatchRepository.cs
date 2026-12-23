using Microsoft.EntityFrameworkCore;
using SettleCore.Application.Abstractions;
using SettleCore.Domain.Common.Enums;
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

    public async Task<IReadOnlyList<ReconciliationMatch>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        List<ReconciliationMatch> all = await _dbContext.ReconciliationMatches
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return all.OrderByDescending(m => m.MatchedAtUtc).ToArray().AsReadOnly();
    }

    public async Task<PagedResult<ReconciliationMatch>> GetPagedAsync(
        MatchStrategy? strategy,
        PaymentChannel? channel,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        IQueryable<ReconciliationMatch> query = _dbContext.ReconciliationMatches.AsNoTracking();

        if (strategy.HasValue)
        {
            query = query.Where(m => m.Strategy == strategy.Value);
        }

        if (channel.HasValue)
        {
            query = from match in query
                    join stmt in _dbContext.ExternalStatementLines.AsNoTracking()
                        on match.StatementLineId equals stmt.Id
                    where stmt.Channel == channel.Value
                    select match;
        }

        List<ReconciliationMatch> filtered = await query.ToListAsync(cancellationToken);
        List<ReconciliationMatch> ordered = filtered
            .OrderByDescending(m => m.MatchedAtUtc)
            .ToList();

        IReadOnlyList<ReconciliationMatch> pageItems = ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToArray()
            .AsReadOnly();

        return new PagedResult<ReconciliationMatch>(pageItems, page, pageSize, ordered.Count);
    }

    public Task AddAsync(ReconciliationMatch match, CancellationToken cancellationToken = default) =>
        _dbContext.ReconciliationMatches.AddAsync(match, cancellationToken).AsTask();

    public Task AddRangeAsync(IEnumerable<ReconciliationMatch> matches, CancellationToken cancellationToken = default) =>
        _dbContext.ReconciliationMatches.AddRangeAsync(matches, cancellationToken);
}
