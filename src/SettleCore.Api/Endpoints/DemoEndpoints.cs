using SettleCore.Application.DTOs;
using SettleCore.Application.UseCases;

namespace SettleCore.Api.Endpoints;

public static class DemoEndpoints
{
    public static IEndpointRouteBuilder MapDemoEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/v1/demo")
            .WithTags("Demo");

        group.MapPost("/seed", async (
            int? seed,
            IngestionOrchestrator orchestrator,
            CancellationToken ct) =>
        {
            DemoSeedResponseDto result = await orchestrator.SeedSyntheticDemoAsync(seed ?? 42, ct);
            return Results.Ok(result);
        })
        .WithName("SeedSyntheticDemo")
        .WithSummary("Seed realistic deterministic multi-channel merchant demo data")
        .Produces<DemoSeedResponseDto>(StatusCodes.Status200OK);

        return app;
    }
}
