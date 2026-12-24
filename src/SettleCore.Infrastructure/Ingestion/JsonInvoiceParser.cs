using System.Globalization;
using System.Text.Json;
using SettleCore.Application.Abstractions;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Common.Exceptions;
using SettleCore.Domain.Reconciliation;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Infrastructure.Ingestion;

public sealed class JsonInvoiceParser : IInvoiceFileParser
{
    public string Format => "json";
    private const int MaxRows = 50_000;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<ParseResult<InternalInvoice>> ParseAsync(
        Stream content,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        List<InternalInvoice> validRecords = [];
        List<RowParseError> errors = [];

        List<InvoiceJsonDto>? items;
        try
        {
            items = await JsonSerializer.DeserializeAsync<List<InvoiceJsonDto>>(content, JsonOptions, cancellationToken);
        }
        catch (JsonException ex)
        {
            errors.Add(new RowParseError(1, "Json", string.Empty, $"Invalid JSON payload: {ex.Message}"));
            return new ParseResult<InternalInvoice>(validRecords.AsReadOnly(), errors.AsReadOnly());
        }

        if (items is null)
        {
            return new ParseResult<InternalInvoice>(validRecords.AsReadOnly(), errors.AsReadOnly());
        }

        if (items.Count > MaxRows)
        {
            throw new InvalidDataException($"JSON input exceeds maximum allowed item limit of {MaxRows} items.");
        }

        for (int i = 0; i < items.Count; i++)
        {
            int lineNumber = i + 1;
            InvoiceJsonDto dto = items[i];

            if (!Enum.TryParse<PaymentChannel>(dto.Channel, ignoreCase: true, out PaymentChannel channel))
            {
                errors.Add(new RowParseError(lineNumber, "Channel", dto.Channel ?? string.Empty, $"Invalid payment channel '{dto.Channel}'."));
                continue;
            }

            if (!DateTimeOffset.TryParse(
                dto.IssuedAtUtc,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out DateTimeOffset issuedAtUtc))
            {
                errors.Add(new RowParseError(lineNumber, "IssuedAtUtc", dto.IssuedAtUtc ?? string.Empty, $"Invalid ISO-8601 timestamp '{dto.IssuedAtUtc}'."));
                continue;
            }

            try
            {
                Money money = Money.Of(dto.GrossAmount, dto.Currency ?? string.Empty);
                InternalInvoice invoice = InternalInvoice.Create(
                    dto.InvoiceNumber ?? string.Empty,
                    channel,
                    money,
                    issuedAtUtc,
                    dto.Description);
                validRecords.Add(invoice);
            }
            catch (DomainException ex)
            {
                errors.Add(new RowParseError(lineNumber, "DomainValidation", dto.InvoiceNumber ?? string.Empty, ex.Message));
            }
        }

        return new ParseResult<InternalInvoice>(validRecords.AsReadOnly(), errors.AsReadOnly());
    }

    private sealed record InvoiceJsonDto(
        string? InvoiceNumber,
        string? Channel,
        decimal GrossAmount,
        string? Currency,
        string? IssuedAtUtc,
        string? Description = null);
}
