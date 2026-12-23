using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Reconciliation;

namespace SettleCore.Application.Abstractions;

public interface IInvoiceRepository
{
    Task<InternalInvoice?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InternalInvoice>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InternalInvoice>> GetOpenInvoicesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlySet<string>> GetExistingInvoiceNumbersAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InternalInvoice>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<PagedResult<InternalInvoice>> GetPagedAsync(
        InvoiceStatus? status,
        PaymentChannel? channel,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task AddAsync(InternalInvoice invoice, CancellationToken cancellationToken = default);
    Task AddRangeAsync(IEnumerable<InternalInvoice> invoices, CancellationToken cancellationToken = default);
    Task UpdateAsync(InternalInvoice invoice, CancellationToken cancellationToken = default);
}
