using SettleCore.Domain.Common.Enums;

namespace SettleCore.Application.DTOs;

public sealed record AccountBalanceDto(
    Guid Id,
    string Code,
    string Name,
    AccountType Type,
    EntrySide NormalBalance,
    string Currency,
    bool IsActive,
    decimal TotalDebits,
    decimal TotalCredits,
    decimal NetBalance);

public sealed record JournalLineDto(
    Guid AccountId,
    EntrySide Side,
    decimal Amount,
    string Currency,
    string? Memo);

public sealed record JournalEntryDto(
    Guid Id,
    string ReferenceCode,
    DateTimeOffset PostedAtUtc,
    string Description,
    Guid? ReversesEntryId,
    bool IsReversal,
    decimal TotalDebits,
    decimal TotalCredits,
    string Currency,
    IReadOnlyList<JournalLineDto> Lines);

public sealed record ReverseJournalRequestDto(string Reason);

public sealed record TrialBalanceDto(
    DateTimeOffset AsOfUtc,
    string Currency,
    IReadOnlyList<AccountBalanceDto> Accounts,
    decimal GrandTotalDebits,
    decimal GrandTotalCredits,
    bool IsBalanced);
