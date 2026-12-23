using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using SettleCore.Application.Abstractions;
using SettleCore.Application.DTOs;
using SettleCore.Domain.Common.Enums;

namespace SettleCore.IntegrationTests.Api;

public sealed class ReconciliationApiEndToEndTests : IAsyncLifetime
{
    private SettleCoreWebApplicationFactory _factory = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _factory = new SettleCoreWebApplicationFactory();
        await _factory.InitializeAsync();
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task Full_Ingestion_Idempotency_Reconciliation_And_TrialBalance_Workflow_Should_Succeed()
    {
        string root = FindRepoRoot();
        byte[] invoicesBytes = await File.ReadAllBytesAsync(Path.Combine(root, "samples", "invoices-sample.csv"));
        byte[] statementsBytes = await File.ReadAllBytesAsync(Path.Combine(root, "samples", "statements-sample.csv"));

        // 1. Upload invoices CSV
        using var invContent = CreateMultipartCsv("invoices-sample.csv", invoicesBytes);
        HttpResponseMessage invResponse = await _client.PostAsync("/api/v1/ingestion/invoices", invContent);
        Assert.Equal(HttpStatusCode.OK, invResponse.StatusCode);

        IngestionResponseDto? invDto = await invResponse.Content.ReadFromJsonAsync<IngestionResponseDto>(
            SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(invDto);
        Assert.Equal(19, invDto.ImportedCount);
        Assert.Empty(invDto.RowErrors);

        // 2. Upload statements CSV (first time)
        using var stmtContent1 = CreateMultipartCsv("statements-sample.csv", statementsBytes);
        HttpResponseMessage stmtResponse1 = await _client.PostAsync("/api/v1/ingestion/statements", stmtContent1);
        Assert.Equal(HttpStatusCode.OK, stmtResponse1.StatusCode);

        IngestionResponseDto? stmtDto1 = await stmtResponse1.Content.ReadFromJsonAsync<IngestionResponseDto>(
            SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(stmtDto1);
        Assert.Equal(18, stmtDto1.ImportedCount);
        Assert.Equal(1, stmtDto1.SkippedDuplicateFingerprintsCount);
        Assert.Empty(stmtDto1.RowErrors);

        // 3. Re-upload statements CSV (second time -> 100% idempotent)
        using var stmtContent2 = CreateMultipartCsv("statements-sample.csv", statementsBytes);
        HttpResponseMessage stmtResponse2 = await _client.PostAsync("/api/v1/ingestion/statements", stmtContent2);
        Assert.Equal(HttpStatusCode.OK, stmtResponse2.StatusCode);

        IngestionResponseDto? stmtDto2 = await stmtResponse2.Content.ReadFromJsonAsync<IngestionResponseDto>(
            SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(stmtDto2);
        Assert.Equal(0, stmtDto2.ImportedCount);
        Assert.Equal(19, stmtDto2.SkippedDuplicateFingerprintsCount);

        // 4. Execute reconciliation
        HttpResponseMessage runResponse = await _client.PostAsync("/api/v1/reconciliation/run", null);
        Assert.Equal(HttpStatusCode.OK, runResponse.StatusCode);

        ReconciliationExecutionSummaryDto? runSummary =
            await runResponse.Content.ReadFromJsonAsync<ReconciliationExecutionSummaryDto>(
                SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(runSummary);
        Assert.Equal(16, runSummary.MatchedCount);
        Assert.Equal(1, runSummary.DisputedCount);
        Assert.Equal(1, runSummary.IgnoredCount);
        Assert.True(runSummary.MatchesByStrategy[MatchStrategy.Exact] > 0);
        Assert.True(runSummary.MatchesByStrategy[MatchStrategy.MdrTolerance] > 0);
        Assert.True(runSummary.MatchesByStrategy[MatchStrategy.UniqueCodeVariance] > 0);
        Assert.True(runSummary.MatchesByStrategy[MatchStrategy.BatchSettlement] > 0);
        Assert.True(runSummary.MatchesByStrategy[MatchStrategy.PartialSettlement] > 0);

        // 5. Verify dashboard summary & trial balance & query endpoints
        ReconciliationDashboardSummaryDto? dashboard =
            await _client.GetFromJsonAsync<ReconciliationDashboardSummaryDto>(
                "/api/v1/reconciliation/summary", SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(dashboard);
        Assert.Equal(19, dashboard.TotalInvoices);
        Assert.Equal(1, dashboard.OpenDisputeCount);
        Assert.True(dashboard.IsLedgerBalanced);

        TrialBalanceDto? trialBalance =
            await _client.GetFromJsonAsync<TrialBalanceDto>(
                "/api/v1/ledger/trial-balance", SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(trialBalance);
        Assert.True(trialBalance.IsBalanced);
        Assert.Equal(trialBalance.GrandTotalDebits, trialBalance.GrandTotalCredits);
        Assert.True(trialBalance.GrandTotalDebits > 0m);

        PagedResult<InternalInvoiceDto>? pagedInvoices =
            await _client.GetFromJsonAsync<PagedResult<InternalInvoiceDto>>(
                "/api/v1/invoices?page=1&pageSize=10", SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(pagedInvoices);
        Assert.Equal(10, pagedInvoices.Items.Count);
        Assert.Equal(19, pagedInvoices.TotalCount);

        PagedResult<ReconciliationMatchDto>? pagedMatches =
            await _client.GetFromJsonAsync<PagedResult<ReconciliationMatchDto>>(
                "/api/v1/reconciliation/matches?strategy=BatchSettlement", SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(pagedMatches);
        Assert.Single(pagedMatches.Items);
        Assert.Equal(4, pagedMatches.Items[0].InvoiceIds.Count);
    }

    private static MultipartFormDataContent CreateMultipartCsv(string fileName, byte[] content)
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(content);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        form.Add(fileContent, "file", fileName);
        return form;
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "SettleCore.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("Could not locate SettleCore.sln.");
    }
}
