using System.Text;
using SettleCore.Application.Abstractions;
using SettleCore.Application.Reconciliation;
using SettleCore.Application.Reconciliation.Models;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Reconciliation;
using SettleCore.Infrastructure.Ingestion;

namespace SettleCore.IntegrationTests.Ingestion;

public class ParserResilienceTests
{
    [Fact]
    public async Task CsvStatementParser_Should_Handle_Utf8Bom_QuotedCommas_CrlfLf_And_Isolate_BadRows()
    {
        const string csv =
            "Channel,ExternalReference,ValueDate,Amount,Currency,Direction\r\n" +
            "BankTransfer,\"TRF, INV-001\",2026-12-20,100000.00,IDR,Inflow\n" +
            "InvalidChannel,BAD-ROW,2026-12-20,50000.00,IDR,Inflow\r\n" +
            "Qris,QRIS-NEG,2026-12-20,-100.00,IDR,Inflow\n" +
            "Cash,\"CASH \"\"DAILY\"\"\",2026-12-20,75000.00,IDR,Inflow\r\n";

        byte[] bom = Encoding.UTF8.GetPreamble();
        byte[] body = Encoding.UTF8.GetBytes(csv);
        byte[] payload = [.. bom, .. body];

        var parser = new CsvStatementParser();
        await using var stream = new MemoryStream(payload);
        ParseResult<ExternalStatementLine> result = await parser.ParseAsync(stream);

        Assert.Equal(2, result.ValidRecords.Count);
        Assert.Equal(2, result.Errors.Count);
        Assert.Equal("TRF, INV-001", result.ValidRecords[0].ExternalReference);
        Assert.Equal("CASH \"DAILY\"", result.ValidRecords[1].ExternalReference);
        Assert.Equal(3, result.Errors[0].LineNumber);
        Assert.Equal(4, result.Errors[1].LineNumber);
    }

    [Fact]
    public async Task JsonParsers_Should_RoundTrip_Valid_Items_And_Isolate_Malformed_Items()
    {
        const string json = """
        [
          { "invoiceNumber": "INV-J-01", "channel": "Qris", "grossAmount": 100000, "currency": "IDR", "issuedAtUtc": "2026-12-20T09:00:00Z" },
          { "invoiceNumber": "INV-J-BAD", "channel": "Qris", "grossAmount": -50, "currency": "IDR", "issuedAtUtc": "2026-12-20T09:00:00Z" }
        ]
        """;

        var parser = new JsonInvoiceParser();
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        ParseResult<InternalInvoice> result = await parser.ParseAsync(stream);

        Assert.Single(result.ValidRecords);
        Assert.Single(result.Errors);
        Assert.Equal("INV-J-01", result.ValidRecords[0].InvoiceNumber);
        Assert.Equal(2, result.Errors[0].LineNumber);
    }

    [Fact]
    public void SyntheticDatasetGenerator_Should_Be_Deterministic_And_Cover_All_Scenarios()
    {
        var generator = new SyntheticDatasetGenerator();
        SyntheticDataset ds1 = generator.GenerateRealisticMerchantDataset(seed: 42);
        SyntheticDataset ds2 = generator.GenerateRealisticMerchantDataset(seed: 42);

        Assert.Equal(ds1.InvoicesCsv, ds2.InvoicesCsv);
        Assert.Equal(ds1.StatementsCsv, ds2.StatementsCsv);

        var accounts = ChartOfAccountsMap.Create(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var engine = new ReconciliationEngine();

        ReconciliationRunResult result = engine.Execute(new ReconciliationRunRequest(
            ds1.Invoices,
            ds1.Statements,
            new HashSet<Domain.ValueObjects.StatementFingerprint>(),
            accounts,
            new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero)));

        Assert.Contains(result.Matches, m => m.Strategy == MatchStrategy.Exact);
        Assert.Contains(result.Matches, m => m.Strategy == MatchStrategy.MdrTolerance);
        Assert.Contains(result.Matches, m => m.Strategy == MatchStrategy.UniqueCodeVariance);
        Assert.Contains(result.Matches, m => m.Strategy == MatchStrategy.BatchSettlement);
        Assert.Contains(result.Matches, m => m.Strategy == MatchStrategy.PartialSettlement);
        Assert.Equal(1, result.SkippedDuplicateStatementCount);
        Assert.Single(result.IgnoredStatements);
        Assert.Single(result.DisputedStatements);
    }
}
