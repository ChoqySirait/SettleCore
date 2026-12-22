using Microsoft.EntityFrameworkCore.Storage;
using SettleCore.Application.Abstractions;

namespace SettleCore.Infrastructure.Persistence.Repositories;

public sealed class EfUnitOfWork : IUnitOfWork
{
    private readonly SettleCoreDbContext _dbContext;

    public EfUnitOfWork(SettleCoreDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction is not null)
        {
            return await _dbContext.SaveChangesAsync(cancellationToken);
        }

        await using IDbContextTransaction transaction =
            await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        int affected = await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return affected;
    }
}
