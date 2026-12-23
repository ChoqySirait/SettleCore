using SettleCore.Application.Reconciliation.Models;
using SettleCore.Domain.Reconciliation;

namespace SettleCore.Application.Abstractions;

public interface IInvoiceFileParser
{
    string Format { get; }
    Task<ParseResult<InternalInvoice>> ParseAsync(Stream content, CancellationToken cancellationToken = default);
}

public interface IStatementFileParser
{
    string Format { get; }
    Task<ParseResult<ExternalStatementLine>> ParseAsync(Stream content, CancellationToken cancellationToken = default);
}

public interface ISyntheticDatasetGenerator
{
    (IReadOnlyList<InternalInvoice> Invoices, IReadOnlyList<ExternalStatementLine> Statements) Generate(int seed = 42);
}

public interface IChartOfAccountsProvider
{
    Task<ChartOfAccountsMap> EnsureDefaultChartOfAccountsAsync(CancellationToken cancellationToken = default);
}
