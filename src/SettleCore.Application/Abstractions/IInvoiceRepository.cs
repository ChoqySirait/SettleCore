using SettleCore.Domain.Reconciliation;

namespace SettleCore.Application.Abstractions;

public interface IInvoiceRepository
{
    Task<InternalInvoice?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<InternalInvoice>> GetOpenInvoicesAsync(CancellationToken cancellationToken = default);
    Task AddAsync(InternalInvoice invoice, CancellationToken cancellationToken = default);
    Task UpdateAsync(InternalInvoice invoice, CancellationToken cancellationToken = default);
}
