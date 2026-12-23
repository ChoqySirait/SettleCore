using System.Globalization;
using System.Text;
using SettleCore.Application.Abstractions;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Reconciliation;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Infrastructure.Ingestion;

public sealed record SyntheticDataset(
    IReadOnlyList<InternalInvoice> Invoices,
    IReadOnlyList<ExternalStatementLine> Statements,
    string InvoicesCsv,
    string StatementsCsv);

public sealed class SyntheticDatasetGenerator : ISyntheticDatasetGenerator
{
    private const decimal QrisMdrRate = 0.007m;

    public (IReadOnlyList<InternalInvoice> Invoices, IReadOnlyList<ExternalStatementLine> Statements) Generate(int seed = 42)
    {
        SyntheticDataset dataset = GenerateRealisticMerchantDataset(seed);
        return (dataset.Invoices, dataset.Statements);
    }

    public SyntheticDataset GenerateRealisticMerchantDataset(int seed = 42)
    {
        var rng = new Random(seed);
        var baseDate = new DateOnly(2026, 12, 10);
        DateTimeOffset day0 = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

        List<InternalInvoice> invoices = [];
        List<ExternalStatementLine> statements = [];

        // 1. Exact 1-to-1 BankTransfer & VirtualAccount & Cash settlements (6 invoices)
        for (int i = 1; i <= 6; i++)
        {
            PaymentChannel channel = i switch
            {
                <= 2 => PaymentChannel.BankTransfer,
                <= 4 => PaymentChannel.VirtualAccount,
                _ => PaymentChannel.Cash
            };

            decimal amount = (rng.Next(5, 45) * 10_000m) + (i * 1_000m);
            string invNum = $"INV-2026-{i:000}";
            invoices.Add(InternalInvoice.Create(invNum, channel, Money.Of(amount, "IDR"), day0.AddHours(i)));
            statements.Add(ExternalStatementLine.Create(
                channel,
                $"EXACT-{channel.ToString().ToUpperInvariant()}-{invNum}",
                baseDate,
                Money.Of(amount, "IDR"),
                StatementDirection.Inflow));
        }

        // 2. QRIS 1-to-1 settlements with 0.7% MDR deduction (4 invoices on Day+1)
        DateTimeOffset day1 = day0.AddDays(1);
        for (int i = 7; i <= 10; i++)
        {
            decimal gross = rng.Next(8, 30) * 10_000m + (i * 500m);
            Money grossMoney = Money.Of(gross, "IDR");
            Money fee = grossMoney.CalculateFee(QrisMdrRate);
            Money netMoney = grossMoney - fee;

            string invNum = $"INV-2026-{i:000}";
            invoices.Add(InternalInvoice.Create(invNum, PaymentChannel.Qris, grossMoney, day1.AddHours(i - 6)));
            statements.Add(ExternalStatementLine.Create(
                PaymentChannel.Qris,
                $"QRIS-MDR-{invNum}",
                baseDate.AddDays(1),
                netMoney,
                StatementDirection.Inflow));
        }

        // 3. BankTransfer with Unique Payment Codes (+Rp101 to +Rp899) (4 invoices on Day+2)
        DateTimeOffset day2 = day0.AddDays(2);
        for (int i = 11; i <= 14; i++)
        {
            decimal gross = rng.Next(10, 50) * 10_000m;
            decimal uniqueCode = rng.Next(101, 899);
            string invNum = $"INV-2026-{i:000}";

            invoices.Add(InternalInvoice.Create(invNum, PaymentChannel.BankTransfer, Money.Of(gross, "IDR"), day2.AddHours(i - 10)));
            statements.Add(ExternalStatementLine.Create(
                PaymentChannel.BankTransfer,
                $"BT-UNIQ-{invNum}",
                baseDate.AddDays(2),
                Money.Of(gross + uniqueCode, "IDR"),
                StatementDirection.Inflow));
        }

        // 4. T+1 QRIS Batch Settlement (Many-to-One across 4 invoices on Day+3, settled on Day+4)
        DateTimeOffset day3 = day0.AddDays(3);
        Money batchNetTotal = Money.Zero("IDR");
        for (int i = 15; i <= 18; i++)
        {
            decimal gross = (rng.Next(4, 15) * 10_000m) + (i * 250m);
            Money grossMoney = Money.Of(gross, "IDR");
            Money netMoney = grossMoney - grossMoney.CalculateFee(QrisMdrRate);
            batchNetTotal += netMoney;

            invoices.Add(InternalInvoice.Create($"INV-2026-{i:000}", PaymentChannel.Qris, grossMoney, day3.AddHours(i - 14)));
        }

        statements.Add(ExternalStatementLine.Create(
            PaymentChannel.Qris,
            "QRIS-BATCH-20261214",
            baseDate.AddDays(4),
            batchNetTotal,
            StatementDirection.Inflow));

        // 5. Reference-linked Partial Payment (1 invoice on Day+5)
        DateTimeOffset day5 = day0.AddDays(5);
        invoices.Add(InternalInvoice.Create("INV-2026-019", PaymentChannel.BankTransfer, Money.Of(300_000m, "IDR"), day5));
        statements.Add(ExternalStatementLine.Create(
            PaymentChannel.BankTransfer,
            "PARTIAL PAYMENT INV-2026-019",
            baseDate.AddDays(5),
            Money.Of(125_000m, "IDR"),
            StatementDirection.Inflow));

        // 6. Intentional Duplicates (exact + messy whitespace/case of INV-2026-001)
        statements.Add(ExternalStatementLine.Create(
            PaymentChannel.BankTransfer,
            "  exact-banktransfer-inv-2026-001  ",
            baseDate,
            statements[0].Amount,
            StatementDirection.Inflow));

        // 7. Outflow bank admin fee (should be Ignored) & Unmatched inflow (should be Disputed)
        statements.Add(ExternalStatementLine.Create(
            PaymentChannel.BankTransfer,
            "BANK-MONTHLY-ADMIN-FEE",
            baseDate.AddDays(5),
            Money.Of(12_500m, "IDR"),
            StatementDirection.Outflow));

        statements.Add(ExternalStatementLine.Create(
            PaymentChannel.BankTransfer,
            "UNMATCHED-MYSTERY-TRF-999",
            baseDate.AddDays(5),
            Money.Of(47_500m, "IDR"),
            StatementDirection.Inflow));

        string invoicesCsv = ExportInvoicesCsv(invoices);
        string statementsCsv = ExportStatementsCsv(statements);

        return new SyntheticDataset(
            invoices.AsReadOnly(),
            statements.AsReadOnly(),
            invoicesCsv,
            statementsCsv);
    }

    private static string ExportInvoicesCsv(IEnumerable<InternalInvoice> invoices)
    {
        var sb = new StringBuilder();
        sb.AppendLine("InvoiceNumber,Channel,GrossAmount,Currency,IssuedAtUtc");

        foreach (InternalInvoice inv in invoices)
        {
            sb.AppendLine(string.Join(',',
                CsvLineReader.EscapeCsvField(inv.InvoiceNumber),
                inv.Channel.ToString(),
                inv.GrossAmount.Amount.ToString("0.00", CultureInfo.InvariantCulture),
                inv.GrossAmount.Currency,
                inv.IssuedAtUtc.ToString("O", CultureInfo.InvariantCulture)));
        }

        return sb.ToString();
    }

    private static string ExportStatementsCsv(IEnumerable<ExternalStatementLine> statements)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Channel,ExternalReference,ValueDate,Amount,Currency,Direction");

        foreach (ExternalStatementLine stmt in statements)
        {
            sb.AppendLine(string.Join(',',
                stmt.Channel.ToString(),
                CsvLineReader.EscapeCsvField(stmt.ExternalReference),
                stmt.ValueDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                stmt.Amount.Amount.ToString("0.00", CultureInfo.InvariantCulture),
                stmt.Amount.Currency,
                stmt.Direction.ToString()));
        }

        return sb.ToString();
    }
}
