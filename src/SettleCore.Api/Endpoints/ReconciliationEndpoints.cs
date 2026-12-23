using SettleCore.Application.Abstractions;
using SettleCore.Application.DTOs;
using SettleCore.Application.UseCases;
using SettleCore.Domain.Common.Enums;

namespace SettleCore.Api.Endpoints;

public static class ReconciliationEndpoints
{
    public static IEndpointRouteBuilder MapReconciliationEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder reconGroup = app.MapGroup("/api/v1/reconciliation")
            .WithTags("Reconciliation");

        reconGroup.MapPost("/run", async (
            HttpRequest httpRequest,
            ReconciliationOrchestrator orchestrator,
            CancellationToken ct) =>
        {
            ReconciliationRunOptionsDto? options = httpRequest.ContentLength is > 0
                ? await httpRequest.ReadFromJsonAsync<ReconciliationRunOptionsDto>(ct)
                : null;

            ReconciliationExecutionSummaryDto summary = await orchestrator.RunReconciliationAsync(options, ct);
            return Results.Ok(summary);
        })
        .WithName("RunReconciliation")
        .WithSummary("Execute deterministic multi-stage reconciliation and post double-entry journals")
        .Produces<ReconciliationExecutionSummaryDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        reconGroup.MapGet("/summary", async (
            ReconciliationOrchestrator orchestrator,
            CancellationToken ct) =>
        {
            ReconciliationDashboardSummaryDto summary = await orchestrator.GetSummaryAsync(ct);
            return Results.Ok(summary);
        })
        .WithName("GetReconciliationSummary")
        .WithSummary("Get operational reconciliation KPIs and ledger balance check")
        .Produces<ReconciliationDashboardSummaryDto>(StatusCodes.Status200OK);

        reconGroup.MapGet("/matches", async (
            MatchStrategy? strategy,
            PaymentChannel? channel,
            int? page,
            int? pageSize,
            ReconciliationOrchestrator orchestrator,
            CancellationToken ct) =>
        {
            PagedResult<ReconciliationMatchDto> result = await orchestrator.GetMatchesPagedAsync(
                strategy, channel, page ?? 1, pageSize ?? 20, ct);
            return Results.Ok(result);
        })
        .WithName("GetReconciliationMatches")
        .WithSummary("List reconciliation matches with optional filtering and pagination")
        .Produces<PagedResult<ReconciliationMatchDto>>(StatusCodes.Status200OK);

        app.MapGet("/api/v1/invoices", async (
            InvoiceStatus? status,
            PaymentChannel? channel,
            string? search,
            int? page,
            int? pageSize,
            ReconciliationOrchestrator orchestrator,
            CancellationToken ct) =>
        {
            PagedResult<InternalInvoiceDto> result = await orchestrator.GetInvoicesPagedAsync(
                status, channel, search, page ?? 1, pageSize ?? 20, ct);
            return Results.Ok(result);
        })
        .WithTags("Invoices")
        .WithName("GetInvoices")
        .WithSummary("List internal sales invoices with filtering and pagination")
        .Produces<PagedResult<InternalInvoiceDto>>(StatusCodes.Status200OK);

        app.MapGet("/api/v1/statements", async (
            StatementMatchStatus? matchStatus,
            PaymentChannel? channel,
            StatementDirection? direction,
            int? page,
            int? pageSize,
            ReconciliationOrchestrator orchestrator,
            CancellationToken ct) =>
        {
            PagedResult<ExternalStatementLineDto> result = await orchestrator.GetStatementsPagedAsync(
                matchStatus, channel, direction, page ?? 1, pageSize ?? 20, ct);
            return Results.Ok(result);
        })
        .WithTags("Statements")
        .WithName("GetStatements")
        .WithSummary("List external bank/gateway statement lines with filtering and pagination")
        .Produces<PagedResult<ExternalStatementLineDto>>(StatusCodes.Status200OK);

        return app;
    }
}
