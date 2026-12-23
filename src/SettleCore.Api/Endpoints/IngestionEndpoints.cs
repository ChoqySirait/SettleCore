using Microsoft.AspNetCore.Mvc;
using SettleCore.Application.DTOs;
using SettleCore.Application.UseCases;

namespace SettleCore.Api.Endpoints;

public static class IngestionEndpoints
{
    private const long MaxUploadSizeBytes = 10 * 1024 * 1024;
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".csv",
        ".json"
    };

    public static IEndpointRouteBuilder MapIngestionEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/api/v1/ingestion")
            .WithTags("Ingestion");

        group.MapPost("/invoices", async (
            IFormFile file,
            IngestionOrchestrator orchestrator,
            CancellationToken ct) =>
        {
            string format = ValidateAndGetFormat(file);
            await using Stream stream = file.OpenReadStream();
            IngestionResponseDto result = await orchestrator.IngestInvoicesAsync(stream, format, ct);
            return Results.Ok(result);
        })
        .DisableAntiforgery()
        .WithMetadata(new RequestSizeLimitAttribute(MaxUploadSizeBytes))
        .WithName("IngestInvoices")
        .WithSummary("Upload and ingest internal sales invoices (.csv or .json, max 10 MB)")
        .Produces<IngestionResponseDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapPost("/statements", async (
            IFormFile file,
            IngestionOrchestrator orchestrator,
            CancellationToken ct) =>
        {
            string format = ValidateAndGetFormat(file);
            await using Stream stream = file.OpenReadStream();
            IngestionResponseDto result = await orchestrator.IngestStatementsAsync(stream, format, ct);
            return Results.Ok(result);
        })
        .DisableAntiforgery()
        .WithMetadata(new RequestSizeLimitAttribute(MaxUploadSizeBytes))
        .WithName("IngestStatements")
        .WithSummary("Upload and idempotently ingest external bank/gateway statements (.csv or .json, max 10 MB)")
        .Produces<IngestionResponseDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest);

        return app;
    }

    private static string ValidateAndGetFormat(IFormFile? file)
    {
        if (file is null || file.Length == 0)
        {
            throw new ArgumentException("A non-empty file must be uploaded.");
        }

        if (file.Length > MaxUploadSizeBytes)
        {
            throw new ArgumentException($"Uploaded file exceeds maximum allowed size of {MaxUploadSizeBytes / (1024 * 1024)} MB.");
        }

        string extension = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedExtensions.Contains(extension))
        {
            throw new ArgumentException($"Unsupported file extension '{extension}'. Only .csv and .json files are allowed.");
        }

        return extension.TrimStart('.').ToLowerInvariant();
    }
}
