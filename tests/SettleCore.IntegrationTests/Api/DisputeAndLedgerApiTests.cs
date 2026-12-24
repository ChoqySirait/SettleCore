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

        // 2. Inspect dispute queue and resolve disputed statement (omitted ShortfallAccountCode -> defaults to 5200)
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

        // Verify default shortfall debited 5200 (WriteOffExpense) rather than 5100 (MdrExpense)
        List<AccountBalanceDto>? accounts = await _client.GetFromJsonAsync<List<AccountBalanceDto>>(
            "/api/v1/ledger/accounts", SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(accounts);
        AccountBalanceDto writeOffAccount = accounts.Single(a => a.Code == "5200");
        AccountBalanceDto mdrAccount = accounts.Single(a => a.Code == "5100");
        Assert.Equal(Math.Abs(resolvedMatch.VarianceAmount), writeOffAccount.TotalDebits);

        PagedResult<JournalEntryDto>? entriesPage = await _client.GetFromJsonAsync<PagedResult<JournalEntryDto>>(
            "/api/v1/ledger/entries?page=1&pageSize=50", SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(entriesPage);
        JournalEntryDto manualJournal = entriesPage.Items.Single(e => e.Id == resolvedMatch.JournalEntryId.Value);
        Assert.Contains(manualJournal.Lines, l => l.AccountId == writeOffAccount.Id && l.Side == EntrySide.Debit);
        Assert.DoesNotContain(manualJournal.Lines, l => l.AccountId == mdrAccount.Id);

        // 3. Ingest an open invoice and write it off
        const string writeOffCsv =
            "InvoiceNumber,Channel,GrossAmount,Currency,IssuedAtUtc\n" +
            "INV/2026/12/9001,Cash,45000.00,IDR,2026-12-20T10:00:00Z\n";

        using var form = new MultipartFormDataContent();
        var fileBytes = new ByteArrayContent(Encoding.UTF8.GetBytes(writeOffCsv));
        fileBytes.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        form.Add(fileBytes, "file", "writeoff.csv");

        HttpResponseMessage invUploadRes = await _client.PostAsync("/api/v1/ingestion/invoices", form);
        Assert.Equal(HttpStatusCode.OK, invUploadRes.StatusCode);

        PagedResult<InternalInvoiceDto>? foundInv =
            await _client.GetFromJsonAsync<PagedResult<InternalInvoiceDto>>(
                "/api/v1/invoices?search=INV/2026/12/9001", SettleCoreWebApplicationFactory.JsonOptions);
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

    [Fact]
    public async Task Dispute_Resolution_Should_Respect_5100_Override_Reject_Invalid_Account_And_Support_Dev_Reset()
    {
        const string invoiceCsv =
            "InvoiceNumber,Channel,GrossAmount,Currency,IssuedAtUtc,Description\n" +
            "INV/2026/12/9010,Qris,100000.00,IDR,2026-12-20T09:00:00Z,Kedai Kopi Nusantara\n";
        const string statementCsv =
            "Channel,ExternalReference,ValueDate,Amount,Currency,Direction\n" +
            "Qris,QRIS/20261220/GOPAY-9010,2026-12-20,96000.00,IDR,Inflow\n";

        using (var invForm = new MultipartFormDataContent())
        {
            var bytes = new ByteArrayContent(Encoding.UTF8.GetBytes(invoiceCsv));
            bytes.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
            invForm.Add(bytes, "file", "inv.csv");
            Assert.Equal(HttpStatusCode.OK, (await _client.PostAsync("/api/v1/ingestion/invoices", invForm)).StatusCode);
        }

        using (var stmtForm = new MultipartFormDataContent())
        {
            var bytes = new ByteArrayContent(Encoding.UTF8.GetBytes(statementCsv));
            bytes.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
            stmtForm.Add(bytes, "file", "stmt.csv");
            Assert.Equal(HttpStatusCode.OK, (await _client.PostAsync("/api/v1/ingestion/statements", stmtForm)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsync("/api/v1/reconciliation/run", null)).StatusCode);

        List<DisputeQueueItemDto>? disputes = await _client.GetFromJsonAsync<List<DisputeQueueItemDto>>(
            "/api/v1/disputes", SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(disputes);
        DisputeQueueItemDto dispute = Assert.Single(disputes);
        Guid invoiceId = dispute.CandidateInvoices[0].InvoiceId;

        // Invalid account code -> 400 ProblemDetails
        HttpResponseMessage badCodeRes = await _client.PostAsJsonAsync(
            $"/api/v1/disputes/{dispute.Statement.Id}/resolve",
            new ResolveDisputeRequestDto([invoiceId], "Invalid account code test", "9999"),
            SettleCoreWebApplicationFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, badCodeRes.StatusCode);

        // Explicit 5100 override -> debits 5100 (MDR Expense)
        HttpResponseMessage okRes = await _client.PostAsJsonAsync(
            $"/api/v1/disputes/{dispute.Statement.Id}/resolve",
            new ResolveDisputeRequestDto([invoiceId], "Promo MDR surcharge", "5100"),
            SettleCoreWebApplicationFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.OK, okRes.StatusCode);

        ReconciliationMatchDto? match = await okRes.Content.ReadFromJsonAsync<ReconciliationMatchDto>(
            SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(match);
        Assert.NotNull(match.JournalEntryId);

        List<AccountBalanceDto>? accounts = await _client.GetFromJsonAsync<List<AccountBalanceDto>>(
            "/api/v1/ledger/accounts", SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(accounts);
        AccountBalanceDto mdrAccount = accounts.Single(a => a.Code == "5100");
        AccountBalanceDto writeOffAccount = accounts.Single(a => a.Code == "5200");
        Assert.Equal(4_000m, mdrAccount.TotalDebits);
        Assert.Equal(0m, writeOffAccount.TotalDebits);

        // Development reset clears transactional data while preserving the 5 CoA accounts
        HttpResponseMessage resetRes = await _client.PostAsync("/api/dev/reset", null);
        Assert.Equal(HttpStatusCode.OK, resetRes.StatusCode);

        ReconciliationDashboardSummaryDto? afterReset =
            await _client.GetFromJsonAsync<ReconciliationDashboardSummaryDto>(
                "/api/v1/reconciliation/summary", SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(afterReset);
        Assert.Equal(0, afterReset.TotalInvoices);
        Assert.Equal(0, afterReset.TotalStatements);

        List<AccountBalanceDto>? accountsAfterReset = await _client.GetFromJsonAsync<List<AccountBalanceDto>>(
            "/api/v1/ledger/accounts", SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(accountsAfterReset);
        Assert.Equal(5, accountsAfterReset.Count);
    }
}
