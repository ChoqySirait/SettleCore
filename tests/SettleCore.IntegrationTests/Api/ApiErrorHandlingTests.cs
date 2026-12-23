using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using SettleCore.Application.DTOs;

namespace SettleCore.IntegrationTests.Api;

public sealed class ApiErrorHandlingTests : IAsyncLifetime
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
    public async Task Unsupported_File_Extension_Should_Return_400_ProblemDetails()
    {
        using var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(Encoding.UTF8.GetBytes("bad payload"));
        content.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        form.Add(content, "file", "payload.txt");

        HttpResponseMessage response = await _client.PostAsync("/api/v1/ingestion/invoices", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        JsonElement problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(400, problem.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Unknown_Entity_Ids_Should_Return_404_ProblemDetails()
    {
        Guid missingId = Guid.NewGuid();

        HttpResponseMessage resolveRes = await _client.PostAsJsonAsync(
            $"/api/v1/disputes/{missingId}/resolve",
            new ResolveDisputeRequestDto([Guid.NewGuid()], "Audit reason"),
            SettleCoreWebApplicationFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.NotFound, resolveRes.StatusCode);

        HttpResponseMessage writeOffRes = await _client.PostAsJsonAsync(
            $"/api/v1/invoices/{missingId}/write-off",
            new WriteOffInvoiceRequestDto("Audit reason"),
            SettleCoreWebApplicationFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.NotFound, writeOffRes.StatusCode);

        HttpResponseMessage reverseRes = await _client.PostAsJsonAsync(
            $"/api/v1/ledger/entries/{missingId}/reverse",
            new ReverseJournalRequestDto("Audit reason"),
            SettleCoreWebApplicationFactory.JsonOptions);
        Assert.Equal(HttpStatusCode.NotFound, reverseRes.StatusCode);
    }

    [Fact]
    public async Task Empty_Audit_Reason_Should_Return_422_ProblemDetails()
    {
        HttpResponseMessage seedRes = await _client.PostAsync("/api/v1/demo/seed?seed=42", null);
        Assert.Equal(HttpStatusCode.OK, seedRes.StatusCode);

        HttpResponseMessage runRes = await _client.PostAsync("/api/v1/reconciliation/run", null);
        Assert.Equal(HttpStatusCode.OK, runRes.StatusCode);

        List<DisputeQueueItemDto>? disputes =
            await _client.GetFromJsonAsync<List<DisputeQueueItemDto>>(
                "/api/v1/disputes", SettleCoreWebApplicationFactory.JsonOptions);
        Assert.NotNull(disputes);
        DisputeQueueItemDto dispute = Assert.Single(disputes);

        HttpResponseMessage resolveRes = await _client.PostAsJsonAsync(
            $"/api/v1/disputes/{dispute.Statement.Id}/resolve",
            new ResolveDisputeRequestDto([dispute.CandidateInvoices[0].InvoiceId], "   "),
            SettleCoreWebApplicationFactory.JsonOptions);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resolveRes.StatusCode);
        JsonElement problem = await resolveRes.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("INVALID_DOMAIN_STATE", problem.GetProperty("errorCode").GetString());
    }
}
