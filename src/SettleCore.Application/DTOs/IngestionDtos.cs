using SettleCore.Application.Abstractions;

namespace SettleCore.Application.DTOs;

public sealed record IngestionResponseDto(
    int ImportedCount,
    int SkippedDuplicateCount,
    int SkippedDuplicateFingerprintsCount,
    IReadOnlyList<RowParseError> RowErrors);

public sealed record DemoSeedResponseDto(
    int Seed,
    int SeededInvoicesCount,
    int SeededStatementsCount,
    int SkippedDuplicateInvoicesCount,
    int SkippedDuplicateStatementsCount);
