using SettleCore.Application.Abstractions;
using SettleCore.Application.DTOs;
using SettleCore.Application.UseCases;

namespace SettleCore.Api.Endpoints;

public static class DemoEndpoints
{
    public static IEndpointRouteBuilder MapDemoEndpoints(this IEndpointRouteBuilder app, bool isDevelopment)
    {
        RouteGroupBuilder group = app.MapGroup("/api/v1/demo")
            .WithTags("Demo");

        group.MapPost("/seed", async (
            int? seed,
            bool? reset,
            IngestionOrchestrator orchestrator,
            IDevDataResetService resetService,
            CancellationToken ct) =>
        {
            if (reset == true)
            {
                if (!isDevelopment)
                {
                    throw new InvalidOperationException("Resetting transactional data is only permitted in the Development environment.");
                }

                await resetService.ResetTransactionalDataAsync(ct);
            }

            DemoSeedResponseDto result = await orchestrator.SeedSyntheticDemoAsync(seed ?? 42, ct);
            return Results.Ok(result);
        })
        .WithName("SeedSyntheticDemo")
        .WithSummary("Seed realistic deterministic multi-channel merchant demo data")
        .Produces<DemoSeedResponseDto>(StatusCodes.Status200OK);

        if (isDevelopment)
        {
            app.MapPost("/api/dev/reset", async (
                IDevDataResetService resetService,
                CancellationToken ct) =>
            {
                await resetService.ResetTransactionalDataAsync(ct);
                return Results.Ok(new
                {
                    status = "ResetComplete",
                    preserved = "ChartOfAccounts"
                });
            })
            .WithTags("Development")
            .WithName("ResetDevelopmentData")
            .WithSummary("Development-only: clear transactional data while preserving Chart of Accounts")
            .Produces(StatusCodes.Status200OK);
        }

        return app;
    }
}
