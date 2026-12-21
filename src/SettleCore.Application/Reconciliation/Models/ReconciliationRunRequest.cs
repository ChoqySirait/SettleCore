using SettleCore.Domain.Reconciliation;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Application.Reconciliation.Models;

public sealed record ReconciliationRunRequest(
    IReadOnlyCollection<InternalInvoice> Invoices,
    IReadOnlyCollection<ExternalStatementLine> IncomingStatements,
    IReadOnlySet<StatementFingerprint> KnownFingerprints,
    ChartOfAccountsMap Accounts,
    DateTimeOffset RunAtUtc,
    ReconciliationOptions? Options = null);
