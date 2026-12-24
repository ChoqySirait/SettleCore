using System.Globalization;
using SettleCore.Application.Abstractions;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Common.Exceptions;
using SettleCore.Domain.Reconciliation;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Infrastructure.Ingestion;

public sealed class CsvInvoiceParser : IInvoiceFileParser
{
    public string Format => "csv";
    private static readonly string[] RequiredHeaders =
    [
        "InvoiceNumber",
        "Channel",
        "GrossAmount",
        "Currency",
        "IssuedAtUtc"
    ];

    public async Task<ParseResult<InternalInvoice>> ParseAsync(
        Stream content,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        List<InternalInvoice> validRecords = [];
        List<RowParseError> errors = [];
        Dictionary<string, int>? headerIndex = null;

        await foreach ((int lineNumber, string rawLine, string[] fields) in CsvLineReader.ReadRecordsAsync(content, cancellationToken))
        {
            if (headerIndex is null)
            {
                headerIndex = BuildHeaderMap(fields, errors, lineNumber, rawLine);
                if (headerIndex is null)
                {
                    return new ParseResult<InternalInvoice>(validRecords.AsReadOnly(), errors.AsReadOnly());
                }

                continue;
            }

            if (fields.Length < RequiredHeaders.Length)
            {
                errors.Add(new RowParseError(
                    lineNumber,
                    "Row",
                    rawLine,
                    $"Expected at least {RequiredHeaders.Length} columns, but found {fields.Length}."));
                continue;
            }

            TryParseRow(lineNumber, fields, headerIndex, validRecords, errors);
        }

        return new ParseResult<InternalInvoice>(validRecords.AsReadOnly(), errors.AsReadOnly());
    }

    private static Dictionary<string, int>? BuildHeaderMap(
        string[] headers,
        List<RowParseError> errors,
        int lineNumber,
        string rawLine)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < headers.Length; i++)
        {
            string key = headers[i].Trim();
            if (!string.IsNullOrEmpty(key) && !map.ContainsKey(key))
            {
                map[key] = i;
            }
        }

        foreach (string required in RequiredHeaders)
        {
            if (!map.ContainsKey(required))
            {
                errors.Add(new RowParseError(lineNumber, required, rawLine, $"Missing required CSV header '{required}'."));
                return null;
            }
        }

        return map;
    }

    private static void TryParseRow(
        int lineNumber,
        string[] fields,
        Dictionary<string, int> headerIndex,
        List<InternalInvoice> validRecords,
        List<RowParseError> errors)
    {
        string invoiceNumber = fields[headerIndex["InvoiceNumber"]].Trim();
        if (string.IsNullOrWhiteSpace(invoiceNumber))
        {
            errors.Add(new RowParseError(lineNumber, "InvoiceNumber", invoiceNumber, "InvoiceNumber cannot be empty."));
            return;
        }

        string rawChannel = fields[headerIndex["Channel"]].Trim();
        if (!Enum.TryParse<PaymentChannel>(rawChannel, ignoreCase: true, out PaymentChannel channel))
        {
            errors.Add(new RowParseError(lineNumber, "Channel", rawChannel, $"Invalid payment channel '{rawChannel}'."));
            return;
        }

        string rawAmount = fields[headerIndex["GrossAmount"]].Trim();
        if (!decimal.TryParse(rawAmount, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal grossAmount))
        {
            errors.Add(new RowParseError(lineNumber, "GrossAmount", rawAmount, $"Invalid decimal amount '{rawAmount}'."));
            return;
        }

        string rawCurrency = fields[headerIndex["Currency"]].Trim();
        string rawIssuedAt = fields[headerIndex["IssuedAtUtc"]].Trim();
        if (!DateTimeOffset.TryParse(rawIssuedAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTimeOffset issuedAtUtc))
        {
            errors.Add(new RowParseError(lineNumber, "IssuedAtUtc", rawIssuedAt, $"Invalid ISO-8601 timestamp '{rawIssuedAt}'."));
            return;
        }

        string? description = headerIndex.TryGetValue("Description", out int descIdx) && descIdx < fields.Length
            ? fields[descIdx].Trim()
            : null;

        try
        {
            Money money = Money.Of(grossAmount, rawCurrency);
            InternalInvoice invoice = InternalInvoice.Create(invoiceNumber, channel, money, issuedAtUtc, description);
            validRecords.Add(invoice);
        }
        catch (DomainException ex)
        {
            errors.Add(new RowParseError(lineNumber, "DomainValidation", $"{rawAmount} {rawCurrency}", ex.Message));
        }
    }
}
