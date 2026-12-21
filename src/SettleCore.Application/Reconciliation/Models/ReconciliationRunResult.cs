using SettleCore.Domain.Ledger;
using SettleCore.Domain.Reconciliation;

namespace SettleCore.Application.Reconciliation.Models;

public sealed record ReconciliationRunResult(
    IReadOnlyList<ReconciliationMatch> Matches,
    IReadOnlyList<JournalEntry> GeneratedJournalEntries,
    IReadOnlyList<ExternalStatementLine> DisputedStatements,
    IReadOnlyList<ExternalStatementLine> IgnoredStatements,
    int SkippedDuplicateStatementCount,
    IReadOnlyList<string> Warnings);
