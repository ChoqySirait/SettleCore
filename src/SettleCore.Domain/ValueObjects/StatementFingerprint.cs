using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Common.Exceptions;

namespace SettleCore.Domain.ValueObjects;

/// <summary>
/// Deterministic SHA-256 fingerprint for idempotent external statement line ingestion.
/// </summary>
public sealed record StatementFingerprint
{
    public string Value { get; }

    private StatementFingerprint(string value)
    {
        Value = value;
    }

    public static StatementFingerprint Create(
        PaymentChannel channel,
        string externalReference,
        DateOnly valueDate,
        Money amount,
        StatementDirection direction)
    {
        if (string.IsNullOrWhiteSpace(externalReference))
        {
            throw new InvalidDomainStateException("External reference cannot be empty when computing a statement fingerprint.");
        }

        string normalizedReference = string.Join(
                ' ',
                externalReference.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .ToUpperInvariant();

        string canonicalPayload = string.Join(
            '|',
            channel.ToString(),
            normalizedReference,
            valueDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            amount.Currency,
            amount.Amount.ToString("0.0000", CultureInfo.InvariantCulture),
            direction.ToString());

        byte[] hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonicalPayload));
        return new StatementFingerprint(Convert.ToHexStringLower(hashBytes));
    }

    public static StatementFingerprint FromExisting(string hash)
    {
        if (string.IsNullOrWhiteSpace(hash) || hash.Length != 64)
        {
            throw new InvalidDomainStateException("Statement fingerprint hash must be a 64-character SHA-256 hex string.");
        }

        return new StatementFingerprint(hash.ToLowerInvariant());
    }

    public override string ToString() => Value;
}
