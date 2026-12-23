using System.Globalization;
using System.Text.Json;
using SettleCore.Application.Abstractions;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Common.Exceptions;
using SettleCore.Domain.Reconciliation;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Infrastructure.Ingestion;

public sealed class JsonStatementParser : IStatementFileParser
{
    public string Format => "json";
    private const int MaxRows = 50_000;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<ParseResult<ExternalStatementLine>> ParseAsync(
        Stream content,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        List<ExternalStatementLine> validRecords = [];
        List<RowParseError> errors = [];

        List<StatementJsonDto>? items;
        try
        {
            items = await JsonSerializer.DeserializeAsync<List<StatementJsonDto>>(content, JsonOptions, cancellationToken);
        }
        catch (JsonException ex)
        {
            errors.Add(new RowParseError(1, "Json", string.Empty, $"Invalid JSON payload: {ex.Message}"));
            return new ParseResult<ExternalStatementLine>(validRecords.AsReadOnly(), errors.AsReadOnly());
        }

        if (items is null)
        {
            return new ParseResult<ExternalStatementLine>(validRecords.AsReadOnly(), errors.AsReadOnly());
        }

        if (items.Count > MaxRows)
        {
            throw new InvalidDataException($"JSON input exceeds maximum allowed item limit of {MaxRows} items.");
        }

        for (int i = 0; i < items.Count; i++)
        {
            int lineNumber = i + 1;
            StatementJsonDto dto = items[i];

            if (!Enum.TryParse<PaymentChannel>(dto.Channel, ignoreCase: true, out PaymentChannel channel))
            {
                errors.Add(new RowParseError(lineNumber, "Channel", dto.Channel ?? string.Empty, $"Invalid payment channel '{dto.Channel}'."));
                continue;
            }

            if (!DateOnly.TryParseExact(dto.ValueDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly valueDate))
            {
                errors.Add(new RowParseError(lineNumber, "ValueDate", dto.ValueDate ?? string.Empty, "ValueDate must be in yyyy-MM-dd format."));
                continue;
            }

            if (!Enum.TryParse<StatementDirection>(dto.Direction, ignoreCase: true, out StatementDirection direction))
            {
                errors.Add(new RowParseError(lineNumber, "Direction", dto.Direction ?? string.Empty, $"Invalid statement direction '{dto.Direction}'."));
                continue;
            }

            try
            {
                Money money = Money.Of(dto.Amount, dto.Currency ?? string.Empty);
                ExternalStatementLine line = ExternalStatementLine.Create(
                    channel,
                    dto.ExternalReference ?? string.Empty,
                    valueDate,
                    money,
                    direction);
                validRecords.Add(line);
            }
            catch (DomainException ex)
            {
                errors.Add(new RowParseError(lineNumber, "DomainValidation", dto.ExternalReference ?? string.Empty, ex.Message));
            }
        }

        return new ParseResult<ExternalStatementLine>(validRecords.AsReadOnly(), errors.AsReadOnly());
    }

    private sealed record StatementJsonDto(
        string? Channel,
        string? ExternalReference,
        string? ValueDate,
        decimal Amount,
        string? Currency,
        string? Direction);
}
