using SettleCore.Domain.Common.Enums;

namespace SettleCore.Application.DTOs;

public sealed record ReconciliationRunOptionsDto(
    decimal? MdrRoundingTolerance = null,
    decimal? MaxUniqueCodeVariance = null,
    int? MaxSettlementWindowDays = null,
    int? BatchSettlementLookbackDays = null);

public sealed record ReconciliationExecutionSummaryDto(
    int TotalStatementsProcessed,
    int MatchedCount,
    IReadOnlyDictionary<MatchStrategy, int> MatchesByStrategy,
    int DisputedCount,
    int IgnoredCount,
    int SkippedDuplicatesCount,
    int JournalEntriesPosted,
    decimal TotalGrossAmount,
    decimal TotalSettledAmount,
    decimal TotalMdrExpense,
    decimal TotalVarianceIncome,
    string Currency,
    IReadOnlyList<string> Warnings);

public sealed record ReconciliationDashboardSummaryDto(
    int TotalInvoices,
    IReadOnlyDictionary<InvoiceStatus, int> InvoicesByStatus,
    decimal TotalInvoiceGrossAmount,
    decimal TotalInvoiceSettledAmount,
    int TotalStatements,
    IReadOnlyDictionary<StatementMatchStatus, int> StatementsByStatus,
    int OpenDisputeCount,
    decimal AutoMatchRatePercentage,
    decimal TotalSettledCash,
    decimal TotalMdrExpense,
    decimal TotalVarianceIncome,
    bool IsLedgerBalanced,
    string Currency);

public sealed record InternalInvoiceDto(
    Guid Id,
    string InvoiceNumber,
    PaymentChannel Channel,
    decimal GrossAmount,
    decimal SettledAmount,
    decimal RemainingAmount,
    string Currency,
    DateTimeOffset IssuedAtUtc,
    InvoiceStatus Status,
    string? ResolutionReason,
    string? Description = null);

public sealed record ExternalStatementLineDto(
    Guid Id,
    PaymentChannel Channel,
    string ExternalReference,
    DateOnly ValueDate,
    decimal Amount,
    string Currency,
    StatementDirection Direction,
    StatementMatchStatus MatchStatus,
    string Fingerprint,
    string? DisputeReason);

public sealed record ReconciliationMatchDto(
    Guid Id,
    Guid StatementLineId,
    IReadOnlyList<Guid> InvoiceIds,
    MatchStrategy Strategy,
    decimal ExpectedGrossTotal,
    decimal ActualSettledAmount,
    decimal VarianceAmount,
    string Currency,
    Guid? JournalEntryId,
    DateTimeOffset MatchedAtUtc,
    string? Notes);

public sealed record DisputeCandidateInvoiceDto(
    Guid InvoiceId,
    string InvoiceNumber,
    PaymentChannel Channel,
    decimal RemainingAmount,
    string Currency,
    DateTimeOffset IssuedAtUtc,
    decimal AmountVariance,
    decimal AbsoluteVariance);

public sealed record DisputeQueueItemDto(
    ExternalStatementLineDto Statement,
    IReadOnlyList<DisputeCandidateInvoiceDto> CandidateInvoices);

public sealed record ResolveDisputeRequestDto(
    IReadOnlyList<Guid> InvoiceIds,
    string AuditReason,
    string? ShortfallAccountCode = null);

public sealed record WriteOffInvoiceRequestDto(string Reason);
