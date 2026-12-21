using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Reconciliation;

namespace SettleCore.Application.Abstractions;

public interface IStatementParser
{
    PaymentChannel SupportedChannel { get; }
    Task<IReadOnlyList<ExternalStatementLine>> ParseAsync(Stream content, CancellationToken cancellationToken = default);
}
