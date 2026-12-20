using SettleCore.Domain.Common.Exceptions;

namespace SettleCore.Domain.ValueObjects;

/// <summary>
/// Represents an immutable monetary quantity paired with an ISO-4217 currency code.
/// </summary>
public readonly record struct Money
{
    private const int MaxDecimalScale = 4;

    public decimal Amount { get; }
    public string Currency { get; }

    public bool IsZero => Amount == 0m;
    public bool IsPositive => Amount > 0m;
    public bool IsNegative => Amount < 0m;

    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public static Money Of(decimal amount, string currency)
    {
        string normalizedCurrency = NormalizeCurrency(currency);

        if (amount.Scale > MaxDecimalScale)
        {
            throw new InvalidMoneyException(
                $"Monetary amount '{amount}' exceeds the maximum allowed scale of {MaxDecimalScale} decimal places.");
        }

        return new Money(amount, normalizedCurrency);
    }

    public static Money Zero(string currency) => Of(0m, currency);

    public Money Add(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Amount + other.Amount, Currency);
    }

    public Money Subtract(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Amount - other.Amount, Currency);
    }

    public Money Abs() => new(Math.Abs(Amount), Currency);

    public Money Negate() => new(-Amount, Currency);

    /// <summary>
    /// Computes a percentage-based fee using Banker's rounding (<see cref="MidpointRounding.ToEven"/>).
    /// </summary>
    public Money CalculateFee(decimal percentageRate, int decimalPlaces = 2)
    {
        if (percentageRate < 0m || percentageRate > 1m)
        {
            throw new InvalidMoneyException(
                $"Fee rate '{percentageRate}' must be between 0.0 and 1.0 inclusive.");
        }

        if (decimalPlaces < 0 || decimalPlaces > MaxDecimalScale)
        {
            throw new InvalidMoneyException(
                $"Decimal places '{decimalPlaces}' must be between 0 and {MaxDecimalScale} inclusive.");
        }

        decimal fee = Math.Round(Amount * percentageRate, decimalPlaces, MidpointRounding.ToEven);
        return new Money(fee, Currency);
    }

    public static Money operator +(Money left, Money right) => left.Add(right);

    public static Money operator -(Money left, Money right) => left.Subtract(right);

    public static bool operator >(Money left, Money right)
    {
        left.EnsureSameCurrency(right);
        return left.Amount > right.Amount;
    }

    public static bool operator <(Money left, Money right)
    {
        left.EnsureSameCurrency(right);
        return left.Amount < right.Amount;
    }

    public static bool operator >=(Money left, Money right)
    {
        left.EnsureSameCurrency(right);
        return left.Amount >= right.Amount;
    }

    public static bool operator <=(Money left, Money right)
    {
        left.EnsureSameCurrency(right);
        return left.Amount <= right.Amount;
    }

    public void EnsureSameCurrency(Money other)
    {
        if (!string.Equals(Currency, other.Currency, StringComparison.Ordinal))
        {
            throw new CurrencyMismatchException(Currency, other.Currency);
        }
    }

    internal static string NormalizeCurrency(string currency)
    {
        if (string.IsNullOrWhiteSpace(currency))
        {
            throw new InvalidMoneyException("Currency code cannot be empty or whitespace.");
        }

        string normalized = currency.Trim().ToUpperInvariant();
        if (normalized.Length != 3 || !normalized.All(char.IsAsciiLetter))
        {
            throw new InvalidMoneyException(
                $"Currency code '{currency}' must be a valid 3-letter ISO-4217 ASCII code.");
        }

        return normalized;
    }

    public override string ToString() => $"{Currency} {Amount:0.##}";
}
