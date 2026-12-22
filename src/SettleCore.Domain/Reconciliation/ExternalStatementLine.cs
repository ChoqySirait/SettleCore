using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Common.Exceptions;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Domain.Reconciliation;

public sealed class ExternalStatementLine
{
    public Guid Id { get; }
    public PaymentChannel Channel { get; }
    public string ExternalReference { get; }
    public DateOnly ValueDate { get; }
    public Money Amount { get; }
    public StatementDirection Direction { get; }
    public StatementFingerprint Fingerprint { get; }
    public StatementMatchStatus MatchStatus { get; private set; }
    public string? DisputeReason { get; private set; }

    private ExternalStatementLine()
    {
        ExternalReference = null!;
        Fingerprint = null!;
    }

    private ExternalStatementLine(
        Guid id,
        PaymentChannel channel,
        string externalReference,
        DateOnly valueDate,
        Money amount,
        StatementDirection direction,
        StatementFingerprint fingerprint)
    {
        Id = id;
        Channel = channel;
        ExternalReference = externalReference;
        ValueDate = valueDate;
        Amount = amount;
        Direction = direction;
        Fingerprint = fingerprint;
        MatchStatus = StatementMatchStatus.Unmatched;
    }

    public static ExternalStatementLine Create(
        PaymentChannel channel,
        string externalReference,
        DateOnly valueDate,
        Money amount,
        StatementDirection direction)
    {
        if (string.IsNullOrWhiteSpace(externalReference))
        {
            throw new InvalidDomainStateException("External reference cannot be empty or whitespace.");
        }

        if (!amount.IsPositive)
        {
            throw new InvalidMoneyException("External statement line amount must be strictly positive.");
        }

        string trimmedReference = externalReference.Trim();
        StatementFingerprint fingerprint = StatementFingerprint.Create(
            channel,
            trimmedReference,
            valueDate,
            amount,
            direction);

        return new ExternalStatementLine(
            Guid.NewGuid(),
            channel,
            trimmedReference,
            valueDate,
            amount,
            direction,
            fingerprint);
    }

    public void MarkMatched()
    {
        if (MatchStatus is not (StatementMatchStatus.Unmatched or StatementMatchStatus.Disputed))
        {
            throw new InvalidDomainStateException(
                $"Statement line '{ExternalReference}' cannot be matched from status '{MatchStatus}'.");
        }

        MatchStatus = StatementMatchStatus.Matched;
    }

    public void FlagAsDisputed(string reason)
    {
        if (MatchStatus == StatementMatchStatus.Matched)
        {
            throw new InvalidDomainStateException(
                $"Statement line '{ExternalReference}' is already matched and cannot be flagged as disputed.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new InvalidDomainStateException("A non-empty reason is required to dispute a statement line.");
        }

        MatchStatus = StatementMatchStatus.Disputed;
        DisputeReason = reason.Trim();
    }

    public void MarkIgnored(string reason)
    {
        if (MatchStatus == StatementMatchStatus.Matched)
        {
            throw new InvalidDomainStateException(
                $"Statement line '{ExternalReference}' is already matched and cannot be ignored.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new InvalidDomainStateException("A non-empty reason is required to ignore a statement line.");
        }

        MatchStatus = StatementMatchStatus.Ignored;
        DisputeReason = reason.Trim();
    }
}
