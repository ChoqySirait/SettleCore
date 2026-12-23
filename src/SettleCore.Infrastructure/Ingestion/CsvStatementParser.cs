using System.Globalization;
using SettleCore.Application.Abstractions;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Common.Exceptions;
using SettleCore.Domain.Reconciliation;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Infrastructure.Ingestion;

public sealed class CsvStatementParser : IStatementFileParser
{
    public string Format => "csv";
    private static readonly string[] RequiredHeaders =
    [
        "Channel",
        "ExternalReference",
        "ValueDate",
        "Amount",
        "Currency",
        "Direction"
    ];

    public async Task<ParseResult<ExternalStatementLine>> ParseAsync(
        Stream content,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        List<ExternalStatementLine> validRecords = [];
        List<RowParseError> errors = [];
        Dictionary<string, int>? headerIndex = null;

        await foreach ((int lineNumber, string rawLine, string[] fields) in CsvLineReader.ReadRecordsAsync(content, cancellationToken))
        {
            if (headerIndex is null)
            {
                headerIndex = BuildHeaderMap(fields, errors, lineNumber, rawLine);
                if (headerIndex is null)
                {
                    return new ParseResult<ExternalStatementLine>(validRecords.AsReadOnly(), errors.AsReadOnly());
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

        return new ParseResult<ExternalStatementLine>(validRecords.AsReadOnly(), errors.AsReadOnly());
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
        List<ExternalStatementLine> validRecords,
        List<RowParseError> errors)
    {
        string rawChannel = fields[headerIndex["Channel"]].Trim();
        if (!Enum.TryParse<PaymentChannel>(rawChannel, ignoreCase: true, out PaymentChannel channel))
        {
            errors.Add(new RowParseError(lineNumber, "Channel", rawChannel, $"Invalid payment channel '{rawChannel}'."));
            return;
        }

        string externalRef = fields[headerIndex["ExternalReference"]].Trim();
        if (string.IsNullOrWhiteSpace(externalRef))
        {
            errors.Add(new RowParseError(lineNumber, "ExternalReference", externalRef, "ExternalReference cannot be empty."));
            return;
        }

        string rawDate = fields[headerIndex["ValueDate"]].Trim();
        if (!DateOnly.TryParseExact(rawDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly valueDate))
        {
            errors.Add(new RowParseError(lineNumber, "ValueDate", rawDate, "ValueDate must be in yyyy-MM-dd format."));
            return;
        }

        string rawAmount = fields[headerIndex["Amount"]].Trim();
        if (!decimal.TryParse(rawAmount, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal amountValue))
        {
            errors.Add(new RowParseError(lineNumber, "Amount", rawAmount, $"Invalid decimal amount '{rawAmount}'."));
            return;
        }

        string rawCurrency = fields[headerIndex["Currency"]].Trim();
        string rawDirection = fields[headerIndex["Direction"]].Trim();
        if (!Enum.TryParse<StatementDirection>(rawDirection, ignoreCase: true, out StatementDirection direction))
        {
            errors.Add(new RowParseError(lineNumber, "Direction", rawDirection, $"Invalid statement direction '{rawDirection}'."));
            return;
        }

        try
        {
            Money money = Money.Of(amountValue, rawCurrency);
            ExternalStatementLine statement = ExternalStatementLine.Create(
                channel,
                externalRef,
                valueDate,
                money,
                direction);
            validRecords.Add(statement);
        }
        catch (DomainException ex)
        {
            errors.Add(new RowParseError(lineNumber, "DomainValidation", $"{rawAmount} {rawCurrency}", ex.Message));
        }
    }
}
