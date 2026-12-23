using SettleCore.Application.Abstractions;
using SettleCore.Application.DTOs;
using SettleCore.Application.UseCases;

namespace SettleCore.Api.Endpoints;

public static class LedgerEndpoints
{
    public static IEndpointRouteBuilder MapLedgerEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/v1/ledger")
            .WithTags("Ledger");

        group.MapGet("/accounts", async (
            LedgerQueryService queryService,
            CancellationToken ct) =>
        {
            IReadOnlyList<AccountBalanceDto> accounts = await queryService.GetAccountsWithBalancesAsync(ct);
            return Results.Ok(accounts);
        })
        .WithName("GetLedgerAccounts")
        .WithSummary("List chart of accounts with computed debit/credit totals and net balances")
        .Produces<IReadOnlyList<AccountBalanceDto>>(StatusCodes.Status200OK);

        group.MapGet("/entries", async (
            string? search,
            bool? onlyReversals,
            int? page,
            int? pageSize,
            LedgerQueryService queryService,
            CancellationToken ct) =>
        {
            PagedResult<JournalEntryDto> entries = await queryService.GetJournalEntriesAsync(
                page ?? 1, pageSize ?? 20, search, onlyReversals, ct);
            return Results.Ok(entries);
        })
        .WithName("GetJournalEntries")
        .WithSummary("List posted immutable journal entries with pagination and filtering")
        .Produces<PagedResult<JournalEntryDto>>(StatusCodes.Status200OK);

        group.MapPost("/entries/{entryId:guid}/reverse", async (
            Guid entryId,
            ReverseJournalRequestDto request,
            LedgerQueryService queryService,
            CancellationToken ct) =>
        {
            JournalEntryDto reversal = await queryService.ReverseJournalEntryAsync(entryId, request, ct);
            return Results.Created($"/api/v1/ledger/entries/{reversal.Id}", reversal);
        })
        .WithName("ReverseJournalEntry")
        .WithSummary("Post an immutable compensating reversal entry for an existing journal entry")
        .Produces<JournalEntryDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        group.MapGet("/trial-balance", async (
            LedgerQueryService queryService,
            CancellationToken ct) =>
        {
            TrialBalanceDto trialBalance = await queryService.GetTrialBalanceAsync(ct);
            return Results.Ok(trialBalance);
        })
        .WithName("GetTrialBalance")
        .WithSummary("Compute full double-entry Trial Balance across all accounts")
        .Produces<TrialBalanceDto>(StatusCodes.Status200OK);

        return app;
    }
}
