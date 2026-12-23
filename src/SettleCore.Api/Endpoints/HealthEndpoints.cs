namespace SettleCore.Api.Endpoints;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/health", () => Results.Ok(new
        {
            status = "Healthy",
            service = "SettleCore.Api",
            timestampUtc = DateTimeOffset.UtcNow
        }))
        .WithName("GetHealth")
        .WithTags("Health")
        .Produces(StatusCodes.Status200OK);

        return app;
    }
}
