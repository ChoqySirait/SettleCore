using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Common.Exceptions;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Domain.Reconciliation;

public sealed class InternalInvoice
{
    public Guid Id { get; }
    public string InvoiceNumber { get; }
    public PaymentChannel Channel { get; }
    public Money GrossAmount { get; }
    public DateTimeOffset IssuedAtUtc { get; }
    public string? Description { get; }
    public InvoiceStatus Status { get; private set; }
    public Money SettledAmount { get; private set; }
    public string? ResolutionReason { get; private set; }

    public Money RemainingAmount => GrossAmount - SettledAmount;

    private InternalInvoice()
    {
        InvoiceNumber = null!;
    }

    private InternalInvoice(
        Guid id,
        string invoiceNumber,
        PaymentChannel channel,
        Money grossAmount,
        DateTimeOffset issuedAtUtc,
        string? description)
    {
        Id = id;
        InvoiceNumber = invoiceNumber;
        Channel = channel;
        GrossAmount = grossAmount;
        IssuedAtUtc = issuedAtUtc;
        Description = description;
        Status = InvoiceStatus.Unmatched;
        SettledAmount = Money.Zero(grossAmount.Currency);
    }

    public static InternalInvoice Create(
        string invoiceNumber,
        PaymentChannel channel,
        Money grossAmount,
        DateTimeOffset issuedAtUtc,
        string? description = null)
    {
        if (string.IsNullOrWhiteSpace(invoiceNumber))
        {
            throw new InvalidDomainStateException("Invoice number cannot be empty or whitespace.");
        }

        if (!grossAmount.IsPositive)
        {
            throw new InvalidMoneyException("Invoice gross amount must be strictly positive.");
        }

        string? normalizedDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();

        return new InternalInvoice(
            Guid.NewGuid(),
            invoiceNumber.Trim(),
            channel,
            grossAmount,
            issuedAtUtc,
            normalizedDescription);
    }

    public void ApplySettlement(Money settledAmount)
    {
        EnsureOpenForSettlement();
        GrossAmount.EnsureSameCurrency(settledAmount);

        if (!settledAmount.IsPositive)
        {
            throw new InvalidMoneyException("Settlement amount must be strictly positive.");
        }

        if (settledAmount > RemainingAmount)
        {
            throw new InvalidDomainStateException(
                $"Settlement amount ({settledAmount}) exceeds remaining invoice balance ({RemainingAmount}).");
        }

        SettledAmount += settledAmount;
        Status = RemainingAmount.IsZero ? InvoiceStatus.Matched : InvoiceStatus.PartiallySettled;
    }

    public void MarkMatchedWithVariance(Money actualSettledAmount, string reason)
    {
        EnsureOpenForSettlement();
        GrossAmount.EnsureSameCurrency(actualSettledAmount);

        if (!actualSettledAmount.IsPositive)
        {
            throw new InvalidMoneyException("Actual settled amount must be strictly positive.");
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new InvalidDomainStateException("A non-empty reason is required when matching with variance.");
        }

        SettledAmount += actualSettledAmount;
        Status = InvoiceStatus.MatchedWithVariance;
        ResolutionReason = reason.Trim();
    }

    public void WriteOff(string reason)
    {
        EnsureOpenForSettlement();

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new InvalidDomainStateException("A non-empty audit reason is required to write off an invoice.");
        }

        Status = InvoiceStatus.WrittenOff;
        ResolutionReason = reason.Trim();
    }

    private void EnsureOpenForSettlement()
    {
        if (Status is not (InvoiceStatus.Unmatched or InvoiceStatus.PartiallySettled))
        {
            throw new InvalidDomainStateException(
                $"Invoice '{InvoiceNumber}' cannot be modified because its status is '{Status}'.");
        }
    }
}
