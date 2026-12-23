using SettleCore.Application.DTOs;
using SettleCore.Application.UseCases;

namespace SettleCore.Api.Endpoints;

public static class DisputeEndpoints
{
    public static IEndpointRouteBuilder MapDisputeEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder disputeGroup = app.MapGroup("/api/v1/disputes")
            .WithTags("Disputes");

        disputeGroup.MapGet("/", async (
            ReconciliationOrchestrator orchestrator,
            CancellationToken ct) =>
        {
            IReadOnlyList<DisputeQueueItemDto> queue = await orchestrator.GetDisputeQueueAsync(ct);
            return Results.Ok(queue);
        })
        .WithName("GetDisputeQueue")
        .WithSummary("List disputed statement lines enriched with candidate open invoices")
        .Produces<IReadOnlyList<DisputeQueueItemDto>>(StatusCodes.Status200OK);

        disputeGroup.MapPost("/{statementLineId:guid}/resolve", async (
            Guid statementLineId,
            ResolveDisputeRequestDto request,
            ReconciliationOrchestrator orchestrator,
            CancellationToken ct) =>
        {
            ReconciliationMatchDto match = await orchestrator.ResolveDisputeAsync(statementLineId, request, ct);
            return Results.Ok(match);
        })
        .WithName("ResolveDispute")
        .WithSummary("Manually resolve a disputed statement against one or more open invoices")
        .Produces<ReconciliationMatchDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        app.MapPost("/api/v1/invoices/{invoiceId:guid}/write-off", async (
            Guid invoiceId,
            WriteOffInvoiceRequestDto request,
            ReconciliationOrchestrator orchestrator,
            CancellationToken ct) =>
        {
            JournalEntryDto journal = await orchestrator.WriteOffInvoiceAsync(invoiceId, request, ct);
            return Results.Created($"/api/v1/ledger/entries/{journal.Id}", journal);
        })
        .WithTags("Invoices")
        .WithName("WriteOffInvoice")
        .WithSummary("Write off an open invoice balance and post a balanced write-off journal entry")
        .Produces<JournalEntryDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return app;
    }
}
