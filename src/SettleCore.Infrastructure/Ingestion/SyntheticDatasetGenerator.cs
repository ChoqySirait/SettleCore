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

    private static readonly string[] ExactDescriptions =
    [
        "CV Karya Mandiri - Pengadaan ATK",
        "Toko Sembako Berkah - Grosir Beras",
        "Kedai Kopi Nusantara - Biji Arabika",
        "UD Maju Bersama - Bahan Kemasan",
        "Warung Bu Sari - Penjualan Harian",
        "Apotek Sehat Jaya - Retail Counter"
    ];

    private static readonly string[] ExactStatementRefs =
    [
        "BIFAST/BCA/261210/0192",
        "TRF/MANDIRI/261210/4408",
        "VA/BCA/88012/0003",
        "VA/BRI/99201/0004",
        "SETOR-TUNAI/KASIR-01/1012",
        "SETOR-TUNAI/KASIR-02/1012"
    ];

    private static readonly string[] QrisDescriptions =
    [
        "Kedai Kopi Nusantara - POS QRIS #107",
        "Toko Roti Harum - POS QRIS #108",
        "Klinik Pratama Sentosa - QRIS #109",
        "Minimarket Amanah - POS QRIS #110"
    ];

    private static readonly string[] QrisStatementRefs =
    [
        "QRIS/20261211/GOPAY-8841",
        "QRIS/20261211/OVO-3109",
        "QRIS/20261211/DANA-5520",
        "QRIS/20261211/SHOPEEPAY-7714"
    ];

    private static readonly string[] UniqueCodeDescriptions =
    [
        "PT Sinar Pangan - Order Bahan Baku",
        "CV Bintang Timur - Pengiriman Logistik",
        "Toko Elektronik Jaya - Peralatan Kasir",
        "Bengkel Motor Sejahtera - Suku Cadang"
    ];

    private static readonly string[] UniqueCodeStatementRefs =
    [
        "TRF/MANDIRI/261212/6102",
        "BIFAST/BCA/261212/3389",
        "TRF/BRI/261212/7194",
        "BIFAST/BNI/261212/2045"
    ];

    private static readonly string[] BatchQrisDescriptions =
    [
        "Kedai Kopi Nusantara - QRIS Sore #115",
        "Kedai Kopi Nusantara - QRIS Malam #116",
        "Toko Sembako Berkah - QRIS Counter #117",
        "UD Maju Bersama - QRIS Pickup #118"
    ];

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

        // 1. Exact 1-to-1 BankTransfer, VirtualAccount & Cash settlements (6 invoices)
        for (int i = 0; i < 6; i++)
        {
            int seq = i + 1;
            PaymentChannel channel = seq switch
            {
                <= 2 => PaymentChannel.BankTransfer,
                <= 4 => PaymentChannel.VirtualAccount,
                _ => PaymentChannel.Cash
            };

            decimal amount = (rng.Next(5, 45) * 10_000m) + (seq * 1_000m);
            string invNum = $"INV/2026/12/{seq:0000}";
            invoices.Add(InternalInvoice.Create(
                invNum,
                channel,
                Money.Of(amount, "IDR"),
                day0.AddHours(seq),
                ExactDescriptions[i]));

            statements.Add(ExternalStatementLine.Create(
                channel,
                ExactStatementRefs[i],
                baseDate,
                Money.Of(amount, "IDR"),
                StatementDirection.Inflow));
        }

        // 2. QRIS 1-to-1 settlements with 0.7% MDR deduction (4 invoices on Day+1)
        DateTimeOffset day1 = day0.AddDays(1);
        for (int i = 0; i < 4; i++)
        {
            int seq = i + 7;
            decimal gross = ((i + 1) * 50_000m) + (rng.Next(1, 5) * 10_000m) + (seq * 500m);
            Money grossMoney = Money.Of(gross, "IDR");
            Money fee = grossMoney.CalculateFee(QrisMdrRate);
            Money netMoney = grossMoney - fee;

            string invNum = $"INV/2026/12/{seq:0000}";
            invoices.Add(InternalInvoice.Create(
                invNum,
                PaymentChannel.Qris,
                grossMoney,
                day1.AddHours(i + 1),
                QrisDescriptions[i]));

            statements.Add(ExternalStatementLine.Create(
                PaymentChannel.Qris,
                QrisStatementRefs[i],
                baseDate.AddDays(1),
                netMoney,
                StatementDirection.Inflow));
        }

        // 3. BankTransfer with Unique Payment Codes (+Rp101 to +Rp899) (4 invoices on Day+2)
        DateTimeOffset day2 = day0.AddDays(2);
        for (int i = 0; i < 4; i++)
        {
            int seq = i + 11;
            decimal gross = ((i + 2) * 100_000m) + (rng.Next(1, 8) * 10_000m);
            decimal uniqueCode = rng.Next(101, 899);
            string invNum = $"INV/2026/12/{seq:0000}";

            invoices.Add(InternalInvoice.Create(
                invNum,
                PaymentChannel.BankTransfer,
                Money.Of(gross, "IDR"),
                day2.AddHours(i + 1),
                UniqueCodeDescriptions[i]));

            statements.Add(ExternalStatementLine.Create(
                PaymentChannel.BankTransfer,
                UniqueCodeStatementRefs[i],
                baseDate.AddDays(2),
                Money.Of(gross + uniqueCode, "IDR"),
                StatementDirection.Inflow));
        }

        // 4. T+1 QRIS Batch Settlement (Many-to-One across 4 invoices on Day+3, settled on Day+4)
        DateTimeOffset day3 = day0.AddDays(3);
        Money batchNetTotal = Money.Zero("IDR");
        for (int i = 0; i < 4; i++)
        {
            int seq = i + 15;
            decimal gross = (rng.Next(4, 15) * 10_000m) + (seq * 250m);
            Money grossMoney = Money.Of(gross, "IDR");
            Money netMoney = grossMoney - grossMoney.CalculateFee(QrisMdrRate);
            batchNetTotal += netMoney;

            invoices.Add(InternalInvoice.Create(
                $"INV/2026/12/{seq:0000}",
                PaymentChannel.Qris,
                grossMoney,
                day3.AddHours(i + 1),
                BatchQrisDescriptions[i]));
        }

        statements.Add(ExternalStatementLine.Create(
            PaymentChannel.Qris,
            "SETTLE-BATCH/MIDTRANS/261214-01",
            baseDate.AddDays(4),
            batchNetTotal,
            StatementDirection.Inflow));

        // 5. Reference-linked Partial Payment (1 invoice on Day+5)
        DateTimeOffset day5 = day0.AddDays(5);
        invoices.Add(InternalInvoice.Create(
            "INV/2026/12/0019",
            PaymentChannel.BankTransfer,
            Money.Of(300_000m, "IDR"),
            day5,
            "CV Karya Mandiri - Termin Pengadaan Tahap 1"));

        statements.Add(ExternalStatementLine.Create(
            PaymentChannel.BankTransfer,
            "BIFAST/BNI/261215/7731 INV/2026/12/0019",
            baseDate.AddDays(5),
            Money.Of(125_000m, "IDR"),
            StatementDirection.Inflow));

        // 6. Intentional Duplicate (messy whitespace/case of BIFAST/BCA/261210/0192)
        statements.Add(ExternalStatementLine.Create(
            PaymentChannel.BankTransfer,
            "  bifast/bca/261210/0192  ",
            baseDate,
            statements[0].Amount,
            StatementDirection.Inflow));

        // 7. Outflow operational transfer (Ignored) & Unmatched inflow (Disputed)
        statements.Add(ExternalStatementLine.Create(
            PaymentChannel.BankTransfer,
            "OUTFLOW/SUPPLIER/261215-01",
            baseDate.AddDays(5),
            Money.Of(12_500m, "IDR"),
            StatementDirection.Outflow));

        statements.Add(ExternalStatementLine.Create(
            PaymentChannel.BankTransfer,
            "TRF/BRI/261215/9914-UNREF",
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
        sb.AppendLine("InvoiceNumber,Channel,GrossAmount,Currency,IssuedAtUtc,Description");

        foreach (InternalInvoice inv in invoices)
        {
            sb.AppendLine(string.Join(',',
                CsvLineReader.EscapeCsvField(inv.InvoiceNumber),
                inv.Channel.ToString(),
                inv.GrossAmount.Amount.ToString("0.00", CultureInfo.InvariantCulture),
                inv.GrossAmount.Currency,
                inv.IssuedAtUtc.ToString("O", CultureInfo.InvariantCulture),
                CsvLineReader.EscapeCsvField(inv.Description ?? string.Empty)));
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
