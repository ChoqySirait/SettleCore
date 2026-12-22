using Microsoft.EntityFrameworkCore;
using SettleCore.Application.Abstractions;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Reconciliation;

namespace SettleCore.Infrastructure.Persistence.Repositories;

public sealed class InvoiceRepository : IInvoiceRepository
{
    private readonly SettleCoreDbContext _dbContext;

    public InvoiceRepository(SettleCoreDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<InternalInvoice?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _dbContext.InternalInvoices.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

    public async Task<IReadOnlyList<InternalInvoice>> GetOpenInvoicesAsync(CancellationToken cancellationToken = default)
    {
        List<InternalInvoice> open = await _dbContext.InternalInvoices
            .Where(i => i.Status == InvoiceStatus.Unmatched || i.Status == InvoiceStatus.PartiallySettled)
            .OrderBy(i => i.IssuedAtUtc)
            .ToListAsync(cancellationToken);

        return open.AsReadOnly();
    }

    public Task AddAsync(InternalInvoice invoice, CancellationToken cancellationToken = default) =>
        _dbContext.InternalInvoices.AddAsync(invoice, cancellationToken).AsTask();

    public Task UpdateAsync(InternalInvoice invoice, CancellationToken cancellationToken = default)
    {
        if (_dbContext.Entry(invoice).State == EntityState.Detached)
        {
            _dbContext.InternalInvoices.Update(invoice);
        }

        return Task.CompletedTask;
    }
}
