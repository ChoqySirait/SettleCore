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

    public async Task<IReadOnlyList<InternalInvoice>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        List<InternalInvoice> items = await _dbContext.InternalInvoices
            .Where(i => ids.Contains(i.Id))
            .ToListAsync(cancellationToken);

        return items.AsReadOnly();
    }

    public async Task<IReadOnlyList<InternalInvoice>> GetOpenInvoicesAsync(CancellationToken cancellationToken = default)
    {
        List<InternalInvoice> open = await _dbContext.InternalInvoices
            .Where(i => i.Status == InvoiceStatus.Unmatched || i.Status == InvoiceStatus.PartiallySettled)
            .ToListAsync(cancellationToken);

        return open.OrderBy(i => i.IssuedAtUtc).ToArray().AsReadOnly();
    }

    public async Task<IReadOnlySet<string>> GetExistingInvoiceNumbersAsync(CancellationToken cancellationToken = default)
    {
        List<string> numbers = await _dbContext.InternalInvoices
            .AsNoTracking()
            .Select(i => i.InvoiceNumber)
            .ToListAsync(cancellationToken);

        return new HashSet<string>(numbers, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlyList<InternalInvoice>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        List<InternalInvoice> all = await _dbContext.InternalInvoices
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return all.OrderByDescending(i => i.IssuedAtUtc).ToArray().AsReadOnly();
    }

    public async Task<PagedResult<InternalInvoice>> GetPagedAsync(
        InvoiceStatus? status,
        PaymentChannel? channel,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        IQueryable<InternalInvoice> query = _dbContext.InternalInvoices.AsNoTracking();

        if (status.HasValue)
        {
            query = query.Where(i => i.Status == status.Value);
        }

        if (channel.HasValue)
        {
            query = query.Where(i => i.Channel == channel.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim().ToLowerInvariant();
            query = query.Where(i => i.InvoiceNumber.ToLower().Contains(term));
        }

        List<InternalInvoice> filtered = await query.ToListAsync(cancellationToken);
        List<InternalInvoice> ordered = filtered
            .OrderByDescending(i => i.IssuedAtUtc)
            .ThenBy(i => i.InvoiceNumber, StringComparer.Ordinal)
            .ToList();

        IReadOnlyList<InternalInvoice> pageItems = ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToArray()
            .AsReadOnly();

        return new PagedResult<InternalInvoice>(pageItems, page, pageSize, ordered.Count);
    }

    public Task AddAsync(InternalInvoice invoice, CancellationToken cancellationToken = default) =>
        _dbContext.InternalInvoices.AddAsync(invoice, cancellationToken).AsTask();

    public Task AddRangeAsync(IEnumerable<InternalInvoice> invoices, CancellationToken cancellationToken = default) =>
        _dbContext.InternalInvoices.AddRangeAsync(invoices, cancellationToken);

    public Task UpdateAsync(InternalInvoice invoice, CancellationToken cancellationToken = default)
    {
        if (_dbContext.Entry(invoice).State == EntityState.Detached)
        {
            _dbContext.InternalInvoices.Update(invoice);
        }

        return Task.CompletedTask;
    }
}
