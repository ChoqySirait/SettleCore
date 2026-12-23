using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using SettleCore.Application.Abstractions;
using SettleCore.Application.DTOs;
using SettleCore.Domain.Common.Enums;

namespace SettleCore.IntegrationTests.Api;

public sealed class DisputeAndLedgerApiTests : IAsyncLifetime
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
    public async Task Dispute_Resolution_WriteOff_And_Immutable_Journal_Reversal_Workflow_Should_Succeed()
    {
        // 1. Seed demo data & run reconciliation
        HttpResponseMessage seedRes = await _client.PostAsync("/api/v1/demo/seed?seed=42", null);
        Assert.Equal(HttpStatusCode.OK, seedRes.StatusCode);

        HttpResponseMessage runRes = await _client.PostAsync("/api/v1/reconciliation/run", null);
        Assert.Equal(HttpStatusCode.OK, runRes.StatusCode);

        // 2. Inspect dispute queue and resolve disputed statement with candidate invoice
        List<DisputeQueueItemDto>? disputes =
            await _client.GetFromJsonAsync<List<DisputeQueueItemDto>>(
                "/api/v1/disputes", SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(disputes);
        DisputeQueueItemDto dispute = Assert.Single(disputes);
        Assert.NotEmpty(dispute.CandidateInvoices);

        Guid candidateInvoiceId = dispute.CandidateInvoices[0].InvoiceId;
        HttpResponseMessage resolveRes = await _client.PostAsJsonAsync(
            $"/api/v1/disputes/{dispute.Statement.Id}/resolve",
            new ResolveDisputeRequestDto([candidateInvoiceId], "Confirmed manual settlement adjustment"),
            SettleCoreWebApplicationFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.OK, resolveRes.StatusCode);

        ReconciliationMatchDto? resolvedMatch = await resolveRes.Content.ReadFromJsonAsync<ReconciliationMatchDto>(
            SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(resolvedMatch);
        Assert.Equal(MatchStrategy.ManualResolution, resolvedMatch.Strategy);
        Assert.NotNull(resolvedMatch.JournalEntryId);

        // 3. Ingest an open invoice and write it off
        const string writeOffCsv =
            "InvoiceNumber,Channel,GrossAmount,Currency,IssuedAtUtc\n" +
            "INV-WO-TEST-01,Cash,45000.00,IDR,2026-12-20T10:00:00Z\n";

        using var form = new MultipartFormDataContent();
        var fileBytes = new ByteArrayContent(Encoding.UTF8.GetBytes(writeOffCsv));
        fileBytes.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        form.Add(fileBytes, "file", "writeoff.csv");

        HttpResponseMessage invUploadRes = await _client.PostAsync("/api/v1/ingestion/invoices", form);
        Assert.Equal(HttpStatusCode.OK, invUploadRes.StatusCode);

        PagedResult<InternalInvoiceDto>? foundInv =
            await _client.GetFromJsonAsync<PagedResult<InternalInvoiceDto>>(
                "/api/v1/invoices?search=INV-WO-TEST-01", SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(foundInv);
        Guid writeOffInvoiceId = Assert.Single(foundInv.Items).Id;

        HttpResponseMessage writeOffRes = await _client.PostAsJsonAsync(
            $"/api/v1/invoices/{writeOffInvoiceId}/write-off",
            new WriteOffInvoiceRequestDto("Unrecoverable cash register shortage"),
            SettleCoreWebApplicationFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.Created, writeOffRes.StatusCode);

        JournalEntryDto? writeOffJournal = await writeOffRes.Content.ReadFromJsonAsync<JournalEntryDto>(
            SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(writeOffJournal);
        Assert.Equal(45_000m, writeOffJournal.TotalDebits);
        Assert.Equal(45_000m, writeOffJournal.TotalCredits);

        // 4. Reverse a posted journal entry
        Guid targetJournalId = resolvedMatch.JournalEntryId.Value;
        HttpResponseMessage revRes = await _client.PostAsJsonAsync(
            $"/api/v1/ledger/entries/{targetJournalId}/reverse",
            new ReverseJournalRequestDto("Audit correction"),
            SettleCoreWebApplicationFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.Created, revRes.StatusCode);

        JournalEntryDto? reversal = await revRes.Content.ReadFromJsonAsync<JournalEntryDto>(
            SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(reversal);
        Assert.True(reversal.IsReversal);
        Assert.Equal(targetJournalId, reversal.ReversesEntryId);

        // 5. Attempting to reverse a reversal must return 422 ProblemDetails with INVALID_DOMAIN_STATE
        HttpResponseMessage doubleRevRes = await _client.PostAsJsonAsync(
            $"/api/v1/ledger/entries/{reversal.Id}/reverse",
            new ReverseJournalRequestDto("Attempt double reversal"),
            SettleCoreWebApplicationFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, doubleRevRes.StatusCode);

        JsonElement problem = await doubleRevRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("INVALID_DOMAIN_STATE", problem.GetProperty("errorCode").GetString());

        // 6. Trial balance remains strictly balanced
        TrialBalanceDto? trialBalance = await _client.GetFromJsonAsync<TrialBalanceDto>(
            "/api/v1/ledger/trial-balance", SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(trialBalance);
        Assert.True(trialBalance.IsBalanced);
        Assert.Equal(trialBalance.GrandTotalDebits, trialBalance.GrandTotalCredits);
    }
}
